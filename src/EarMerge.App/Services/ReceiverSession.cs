using System.Net.Sockets;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.App.Services;

public enum ReceiverState { Stopped, Running, Error }

public enum ReceiverError { None, PortInUse, PortDenied, Other }

public delegate IReceiverOutput ReceiverOutputFactory(Mixer mixer, SenderRegistry registry, string? deviceId);

public delegate IReceiverMicrophone ReceiverMicrophoneFactory(SenderRegistry registry, MicrophoneReturn microphoneReturn, string? deviceId);

/// <summary>
/// Sessão do receptor (Etapa 6, parte 2a, D3 a D5): monta e descarta tudo o que <c>tools/ReceiverTest</c> monta, na mesma ordem. Iniciar cria instâncias novas
/// (registro com o atraso de <c>ReceiverDelayMs</c>, mixer, <see cref="UdpAudioReceiver"/> na porta das configurações com o eco, saída, retorno do microfone e controlador);
/// parar descarta o microfone, o soquete e a saída, nessa ordem (a captura não pode escrever num soquete fechado), e libera a porta. Iniciar e parar são idempotentes.
/// <para>
/// Porta em uso ou negada vira <see cref="ReceiverState.Error"/> com o motivo em <see cref="Error"/>, nunca exceção para a interface. Saída e microfone entram por fábricas
/// (D5): o app passa o <c>AudioOutput</c> e o <c>MicrophoneController</c>, os testes passam falsos. Com a sessão rodando, trocar a saída ou o microfone nas configurações
/// troca só aquele componente (o antigo é descartado ANTES do novo abrir: duas saídas lendo o mixer juntas seriam um erro, porque o mixer é de uma thread só) e mantém o
/// registro, os emissores e as chaves de microfone. Porta e atraso só valem na próxima vez que iniciar. O descarte da saída espera a thread dela (até 3 s) na thread da interface.
/// </para>
/// Chamar só da thread da interface. <see cref="StateChanged"/> roda dentro do lock: o tratador só pode sinalizar.
/// </summary>
public sealed class ReceiverSession : IDisposable
{
    private sealed class Running(SenderRegistry registry, Mixer mixer, UdpAudioReceiver receiver, MicrophoneReturn microphoneReturn,
        IReceiverOutput? output, IReceiverMicrophone? microphone, string? outputId, string? microphoneId)
    {
        public SenderRegistry Registry { get; } = registry;
        public Mixer Mixer { get; } = mixer;
        public UdpAudioReceiver Receiver { get; } = receiver;
        public MicrophoneReturn MicrophoneReturn { get; } = microphoneReturn;
        public IReceiverOutput? Output { get; set; } = output;
        public IReceiverMicrophone? Microphone { get; set; } = microphone;
        public string? OutputId { get; set; } = outputId;
        public string? MicrophoneId { get; set; } = microphoneId;
    }

    private readonly Lock _gate = new();
    private readonly SettingsService _settings;
    private readonly ReceiverOutputFactory _createOutput;
    private readonly ReceiverMicrophoneFactory _createMicrophone;
    private volatile Running? _current;
    private volatile int _state;
    private volatile int _error;
    private volatile string _errorDetail = "";
    private volatile int _errorPort;
    private volatile bool _muted;
    private bool _disposed;

    public ReceiverSession(SettingsService settings, ReceiverOutputFactory createOutput, ReceiverMicrophoneFactory createMicrophone)
    {
        _settings = settings;
        _createOutput = createOutput;
        _createMicrophone = createMicrophone;
        settings.Changed += OnSettingsChanged;
    }

    public ReceiverState State => (ReceiverState)_state;

    public ReceiverError Error => (ReceiverError)_error;

    /// <summary>Mensagem técnica do erro, para diagnóstico. A interface mostra o texto pelo <see cref="Error"/>.</summary>
    public string ErrorDetail => _errorDetail;

    /// <summary>A porta que falhou ao iniciar (a das configurações naquele momento), ou 0 sem erro. A tela Configurações só mostra "porta em uso" enquanto a porta salva for esta.</summary>
    public int ErrorPort => _errorPort;

    /// <summary>Porta em que o receptor escuta, ou 0 se não está rodando.</summary>
    public int Port => _current?.Receiver.LocalPort ?? 0;

    public SenderRegistry? Registry => _current?.Registry;

    public MicrophoneReturn? MicrophoneReturn => _current?.MicrophoneReturn;

    public IReceiverOutput? Output => _current?.Output;

    public IReceiverMicrophone? Microphone => _current?.Microphone;

    /// <summary>Mudo do microfone de retorno. Vale para a sessão atual e para as próximas.</summary>
    public bool MicrophoneMuted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (_current is { } running) running.MicrophoneReturn.Muted = value;
        }
    }

    /// <summary>O estado mudou (iniciou, parou ou falhou). Roda na thread que chamou.</summary>
    public event Action? StateChanged;

    /// <summary>Linha de registro (iniciou, parou, falhou) para o log em arquivo. Só texto de eventos, sem IP nem dispositivo.</summary>
    public event Action<string>? LogLine;

    /// <summary>Contadores do soquete e do registro, em texto, para o diagnóstico (D6b). Vazio com a recepção parada.</summary>
    public IReadOnlyList<string> Counters()
    {
        if (_current is not { } running) return [];
        var receiver = running.Receiver;
        var registry = running.Registry;
        return
        [
            $"Pacotes inválidos: {receiver.InvalidPackets}",
            $"Erros de recepção: {receiver.ReceiveErrors}",
            $"Ecos enviados: {receiver.EchosSent}, erros de eco: {receiver.EchoErrors}",
            $"Pacotes de microfone enviados: {receiver.DatagramsSent}, erros: {receiver.SendErrors}",
            $"Emissores: {registry.Count} agora, {registry.Created} criados, {registry.Expired} expirados, {registry.Rejected} rejeitados",
        ];
    }

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_current is not null) return;

            var settings = _settings.Current;
            UdpAudioReceiver? receiver = null;
            IReceiverOutput? output = null;
            IReceiverMicrophone? microphone = null;
            try
            {
                var registry = new SenderRegistry(settings.ReceiverDelayMs);
                var mixer = new Mixer(registry);
                receiver = new UdpAudioReceiver(settings.Port, new ControlEchoResponder().Respond);
                output = _createOutput(mixer, registry, settings.OutputDeviceId);
                receiver.PacketReceived += (SenderKey key, in PacketHeader header, ReadOnlySpan<byte> payload, long now) => registry.Push(key, header, payload, now);
                var microphoneReturn = new MicrophoneReturn(registry, receiver.SendTo) { Muted = _muted };
                microphone = _createMicrophone(registry, microphoneReturn, settings.MicrophoneId);

                output.Start();
                receiver.Start();
                microphone.Start();
                _current = new Running(registry, mixer, receiver, microphoneReturn, output, microphone, settings.OutputDeviceId, settings.MicrophoneId);
                SetState(ReceiverState.Running, ReceiverError.None, "");
            }
            catch (Exception e)
            {
                Release(microphone, receiver, output);
                _errorPort = settings.Port;
                SetState(ReceiverState.Error, e is SocketException socket ? FromSocket(socket.SocketErrorCode) : ReceiverError.Other, $"{e.GetType().Name}: {e.Message}");
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_current is { } running)
            {
                _current = null;
                Release(running.Microphone, running.Receiver, running.Output);
            }
            else if (State != ReceiverState.Error)
            {
                return;
            }

            SetState(ReceiverState.Stopped, ReceiverError.None, "");
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _settings.Changed -= OnSettingsChanged;
        }

        Stop();
    }

    // 10048 e 10013 estão na tabela do SocketError (documentação da Microsoft). O 10013 também vem de outro programa com acesso exclusivo à porta (WSAEACCES).
    private static ReceiverError FromSocket(SocketError code) => code switch
    {
        SocketError.AddressAlreadyInUse => ReceiverError.PortInUse,
        SocketError.AccessDenied => ReceiverError.PortDenied,
        _ => ReceiverError.Other,
    };

    // Ordem do ReceiverTest: o microfone fecha antes do soquete, e a saída por último.
    private static void Release(IReceiverMicrophone? microphone, UdpAudioReceiver? receiver, IReceiverOutput? output)
    {
        // Cada descarte isolado: se um falhar (COM), os outros ainda soltam o soquete e a saída.
        TryDispose(microphone);
        TryDispose(receiver);
        TryDispose(output);
    }

    private static void TryDispose(IDisposable? item)
    {
        try
        {
            item?.Dispose();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
        }
    }

    private void SetState(ReceiverState state, ReceiverError error, string detail)
    {
        _error = (int)error;
        _errorDetail = detail;
        if (error == ReceiverError.None) _errorPort = 0;
        _state = (int)state;
        LogLine?.Invoke(state switch
        {
            ReceiverState.Running => $"recepção iniciada na porta {Port}",
            ReceiverState.Error => $"recepção com erro {error}: {detail}",
            _ => "recepção parada",
        });
        StateChanged?.Invoke();
    }

    private void OnSettingsChanged()
    {
        lock (_gate)
        {
            if (_disposed || _current is not { } running) return;
            var settings = _settings.Current;

            // Falha ao abrir a saída ou o microfone novo não pode subir para quem mudou a configuração (a tela): a sessão para inteira, em erro, e o usuário inicia de novo.
            try
            {
                if (settings.OutputDeviceId != running.OutputId)
                {
                    running.Output?.Dispose(); // antes de criar o novo: o mixer só aceita um leitor
                    running.Output = null;
                    running.OutputId = settings.OutputDeviceId;
                    var next = _createOutput(running.Mixer, running.Registry, settings.OutputDeviceId);
                    running.Output = next; // guardado antes do Start: se o Start falhar, o Release o descarta
                    next.Start();
                }

                if (settings.MicrophoneId != running.MicrophoneId)
                {
                    running.Microphone?.Dispose(); // fecha a captura antiga antes de a nova abrir
                    running.Microphone = null;
                    running.MicrophoneId = settings.MicrophoneId;
                    var next = _createMicrophone(running.Registry, running.MicrophoneReturn, settings.MicrophoneId);
                    running.Microphone = next;
                    next.Start();
                }
            }
            catch (Exception e)
            {
                _current = null;
                Release(running.Microphone, running.Receiver, running.Output);
                SetState(ReceiverState.Error, ReceiverError.Other, $"{e.GetType().Name}: {e.Message}");
            }
        }
    }
}

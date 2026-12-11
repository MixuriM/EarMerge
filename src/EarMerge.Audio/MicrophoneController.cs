using System.Diagnostics;
using EarMerge.Core;

namespace EarMerge.Audio;

/// <summary>
/// Abre e fecha a captura do microfone conforme as chaves por emissor (Etapa 4, D3 e D4): abre só com <see cref="SenderRegistry.AnyMicrophoneEnabled"/>
/// verdadeiro e fecha na hora que fica falso, de modo que sem chave ligada o microfone não é capturado e o indicador do Windows apaga.
/// <para>
/// Tudo o que mexe no dispositivo roda numa thread própria. O aviso do registro (que roda na thread que mudou a chave, talvez a de recepção) e o do
/// Windows (<see cref="DefaultOutputWatcher"/>) só sinalizam, e o laço relê <c>AnyMicrophoneEnabled</c>: avisos fora de ordem ou repetidos dão o mesmo
/// resultado. A decisão é do <see cref="MicrophoneCapturePolicy"/> (Core, testado): falha de abertura não vira laço quente e só o Windows, ou desligar
/// e ligar a chave, libera outra tentativa. Sem microfone o receptor segue normal. Com a entrada padrão (<c>deviceId</c> nulo) a captura troca para o
/// novo microfone quando o padrão muda.
/// </para>
/// As amostras vão para <see cref="MicrophoneReturn.Write"/> só da thread de captura, que é uma por vez: o stream antigo é descartado antes do novo abrir.
/// </summary>
public sealed class MicrophoneController : IReceiverMicrophone
{
    private readonly SenderRegistry _registry;
    private readonly MicrophoneReturn _return;
    private readonly string? _deviceId;
    private readonly AutoResetEvent _signal = new(false);
    private readonly ManualResetEventSlim _quit = new();
    private readonly Thread _worker;
    private DefaultOutputWatcher? _watcher;
    private MicrophoneCapture? _capture;
    private float[] _zeros = new float[1024];
    private string _stopReason = "";
    private MicrophoneFailureReason _stopFailure;
    private volatile int _failureReason;
    private int _pendingStopped, _pendingDevice;
    private long _opens;
    private int _failures;
    private volatile string? _deviceName;
    private volatile int _latencyMs;
    private int _started, _disposed;

    /// <param name="deviceId">Identificador do microfone fixo, ou nulo para seguir a entrada padrão do sistema.</param>
    public MicrophoneController(SenderRegistry registry, MicrophoneReturn microphoneReturn, string? deviceId = null)
    {
        _registry = registry;
        _return = microphoneReturn;
        _deviceId = deviceId;
        _worker = new Thread(Run) { IsBackground = true, Name = "EarMerge.MicrophoneController" };
    }

    /// <summary>Abriu, fechou ou falhou. Roda na thread do controlador: o tratador não pode bloquear nem lançar.</summary>
    public event Action<string>? Log;

    /// <summary>A captura está aberta (o stream do microfone existe).</summary>
    public bool IsOpen => _deviceName is not null;

    public string? DeviceName => _deviceName;

    /// <summary>Latência informada pelo NAudio para a captura aberta (ver <see cref="MicrophoneCapture.LatencyMilliseconds"/>), ou 0 com a captura fechada.</summary>
    public int LatencyMilliseconds => _latencyMs;

    /// <summary>
    /// Motivo da falha mais recente (Etapa 6, parte 2a, D8): da última tentativa de abrir ou da última parada com erro, e <see cref="MicrophoneFailureReason.None"/> depois que uma abertura dá certo.
    /// Fechar porque nenhuma chave está ligada não a apaga: quem mostra decide se há chave ligada. A política de reabertura não olha para este valor.
    /// </summary>
    public MicrophoneFailureReason FailureReason => (MicrophoneFailureReason)_failureReason;

    /// <summary>Quantas vezes o microfone foi aberto.</summary>
    public long Opens => Interlocked.Read(ref _opens);

    /// <summary>Falhas seguidas de abertura no momento (zera quando uma abertura dá certo).</summary>
    public int Failures => Volatile.Read(ref _failures);

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Interlocked.Exchange(ref _started, 1) != 0) throw new InvalidOperationException("O controlador já foi iniciado.");

        _registry.AnyMicrophoneEnabledChanged += Wake;
        _watcher = new DefaultOutputWatcher(OnDeviceChange);
        _worker.Start();
        Wake();
    }

    // Só sinalizam (rodam nas threads do registro e do observador): nada de áudio aqui, e nunca lançam.
    private void Wake()
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        try
        {
            _signal.Set();
        }
        catch (ObjectDisposedException)
        {
            // Dispose concluído entre a checagem e o Set.
        }
    }

    private void OnDeviceChange()
    {
        Volatile.Write(ref _pendingDevice, 1);
        Wake();
    }

    private void OnCaptureStopped(MicrophoneCapture sender, Exception? error)
    {
        if (!ReferenceEquals(sender, Volatile.Read(ref _capture))) return;
        _stopReason = error is null ? "a captura parou" : $"a captura parou com erro: {error.GetType().Name}: {error.Message}";
        _stopFailure = error is null ? MicrophoneFailureReason.None : MicrophoneFailure.From(error);
        Volatile.Write(ref _pendingStopped, 1);
        Wake();
    }

    private void Run()
    {
        var policy = new MicrophoneCapturePolicy(Stopwatch.Frequency);
        WaitHandle[] handles = [_signal, _quit.WaitHandle];
        var waitMs = Timeout.Infinite;
        try
        {
            RunLoop(policy, handles, ref waitMs);
        }
        finally
        {
            Close("encerrando"); // se o Dispose desistiu de esperar a abertura, quem abriu é quem fecha: o indicador do Windows não pode ficar aceso
        }
    }

    private void RunLoop(MicrophoneCapturePolicy policy, WaitHandle[] handles, ref int waitMs)
    {
        while (WaitHandle.WaitAny(handles, waitMs) != 1)
        {
            if (_quit.IsSet) return; // com os dois sinais ligados o WaitAny devolve o primeiro: não abrir o microfone no meio do Dispose
            var now = Stopwatch.GetTimestamp();
            if (Interlocked.Exchange(ref _pendingDevice, 0) == 1)
            {
                policy.Signal();
                if (_deviceId is null && _capture is { } open && !SameDefault(open.DeviceId)) Close("o microfone padrão mudou"); // a decisão abaixo reabre no novo
            }

            if (Interlocked.Exchange(ref _pendingStopped, 0) == 1 && _capture is not null)
            {
                Close(_stopReason);
                if (_stopFailure != MicrophoneFailureReason.None) _failureReason = (int)_stopFailure;
                policy.Stopped(now);
                Volatile.Write(ref _failures, policy.Failures);
            }

            var decision = policy.Decide(_registry.AnyMicrophoneEnabled, _capture is not null, now);
            if (decision.Action == MicrophoneAction.Close)
            {
                Close("nenhuma chave de microfone ligada");
            }
            else if (decision.Action == MicrophoneAction.Open)
            {
                if (TryOpen()) policy.Opened(Stopwatch.GetTimestamp());
                else policy.Failed(Stopwatch.GetTimestamp());
                Volatile.Write(ref _failures, policy.Failures);
            }

            waitMs = decision.WaitMs; // qualquer mudança durante a abertura já deixou o sinal ligado: não se perde
        }
    }

    // Falso se a leitura da entrada padrão falhar: então fica como está, o aviso seguinte decide.
    private static bool SameDefault(string openId)
    {
        try
        {
            return MicrophoneDeviceInfo.DefaultId() is not { } id || string.Equals(id, openId, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return true;
        }
    }

    private bool TryOpen()
    {
        MicrophoneCapture? capture = null;
        try
        {
            capture = MicrophoneCapture.Create(_deviceId);
            var created = capture;
            created.DataAvailable += OnData;
            created.Stopped += error => OnCaptureStopped(created, error);
            Volatile.Write(ref _capture, capture);
            capture.Start();
            _latencyMs = capture.LatencyMilliseconds;
            _deviceName = capture.DeviceName;
            Interlocked.Increment(ref _opens);
            _failureReason = (int)MicrophoneFailureReason.None;
            Emit($"microfone aberto: {capture.DeviceName}, latência informada pelo NAudio {_latencyMs} ms");
            return true;
        }
        catch (Exception e)
        {
            Volatile.Write(ref _capture, null);
            capture?.Dispose();
            _deviceName = null;
            _latencyMs = 0;
            _failureReason = (int)MicrophoneFailure.From(e);
            Emit($"sem microfone: {e.GetType().Name}: {e.Message}");
            return false;
        }
    }

    private void Close(string reason)
    {
        var capture = Interlocked.Exchange(ref _capture, null);
        if (capture is null) return;
        _deviceName = null;
        _latencyMs = 0;
        try
        {
            capture.Dispose();
        }
        catch (Exception)
        {
            // O dispositivo pode já ter sumido; o que importa é não ficar com o stream antigo.
        }

        Emit($"microfone fechado: {reason}");
    }

    // Thread de captura. Aviso de silêncio do Windows: o buffer não vale, entram zeros do mesmo tamanho para o tempo seguir contínuo.
    private void OnData(ReadOnlySpan<float> samples, bool flaggedSilent)
    {
        if (!flaggedSilent)
        {
            _return.Write(samples);
            return;
        }

        if (_zeros.Length < samples.Length) _zeros = new float[samples.Length];
        _return.Write(_zeros.AsSpan(0, samples.Length));
    }

    private void Emit(string message)
    {
        try
        {
            Log?.Invoke(message);
        }
        catch (Exception)
        {
            // Um tratador com defeito não pode derrubar o controle do microfone.
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _registry.AnyMicrophoneEnabledChanged -= Wake;
        _watcher?.Dispose();
        _quit.Set();
        if (_worker.IsAlive && !_worker.Join(TimeSpan.FromSeconds(3))) return; // worker preso na abertura: ele mesmo fecha ao sair (finally do Run)
        Close("encerrando");
        // _signal e _quit ficam sem Dispose de propósito: um aviso atrasado do registro ou do Windows ainda pode chamar Wake, e lançar lá derrubaria a thread de recepção.
    }
}

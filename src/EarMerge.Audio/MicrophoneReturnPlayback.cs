using System.Diagnostics;
using EarMerge.Core;
using NAudio.CoreAudioApi;

namespace EarMerge.Audio;

/// <summary>
/// Toca o microfone de retorno do emissor (<see cref="JitterBuffer"/> do <c>UdpAudioSender.Microphone</c>) no "CABLE Input" (Etapa 4, D5 e D7). Reaproveita o
/// <see cref="AudioOutput"/> com o identificador FIXO do "CABLE Input": nunca segue a saída padrão e nunca muda o dispositivo padrão. O buffer é
/// reiniciado antes de cada abertura da saída (<c>Restart</c>), como o <c>RestartAll</c> do receptor.
/// <para>
/// A cada aviso do Windows (e na partida) relê as saídas e os três papéis padrão e pede a decisão ao Core (<see cref="VirtualCable"/>): sem "CABLE Input"
/// não toca, e com ele como saída padrão em qualquer papel recusa, fecha a saída se estava tocando e volta a tocar quando ele deixa de ser padrão.
/// Falha ao ler o estado dos dispositivos conta como "não sei" e também fecha a saída (nunca como "sem padrão"). Tudo roda numa thread própria; o aviso do
/// Windows só sinaliza. O anti-laço cobre o padrão do sistema; não detecta "Escutar este dispositivo" no "CABLE Output" nem o "CABLE Input" escolhido
/// como alto-falante dentro de um aplicativo.
/// </para>
/// </summary>
public sealed class MicrophoneReturnPlayback : IDisposable
{
    public const int MinEvaluateIntervalMs = 500;
    public const int RetryAfterFailureMs = 2000;

    private readonly JitterBuffer _microphone;
    private readonly AutoResetEvent _signal = new(false);
    private readonly ManualResetEventSlim _quit = new();
    private readonly Thread _worker;
    private readonly Lock _levelGate = new();
    private DefaultOutputWatcher? _watcher;
    private AudioOutput? _output;
    private string? _outputId;
    private string _lastReport = "";
    private Level _level;
    private volatile int _decision = -1;
    private int _started, _disposed;

    public MicrophoneReturnPlayback(JitterBuffer microphone)
    {
        _microphone = microphone;
        _worker = new Thread(Run) { IsBackground = true, Name = "EarMerge.MicrophoneReturnPlayback" };
    }

    /// <summary>Mudou a decisão, o estado da saída ou a lista do VB-Cable. Roda na thread do controlador ou da saída: o tratador não pode bloquear nem lançar.</summary>
    public event Action<string>? Log;

    /// <summary>Última decisão do anti-laço, ou nulo antes da primeira avaliação (ou se a leitura dos dispositivos falhou).</summary>
    public CableReturnDecision? Decision => _decision < 0 ? null : (CableReturnDecision)_decision;

    /// <summary>Estado da saída no "CABLE Input", ou nulo se ela está fechada (sem VB-Cable, laço recusado ou ainda não avaliado).</summary>
    public OutputState? OutputState => Volatile.Read(ref _output)?.State;

    /// <summary>Latência efetiva da saída aberta (a pedida é <see cref="PcmPlayer.RequestedLatencyMilliseconds"/>), ou 0 sem saída.</summary>
    public int LatencyMilliseconds => Volatile.Read(ref _output)?.LatencyMilliseconds ?? 0;

    /// <summary>Pico e RMS do último bloco entregue à saída, de 0 a 1.</summary>
    public Level Level
    {
        get
        {
            lock (_levelGate) return _level;
        }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Interlocked.Exchange(ref _started, 1) != 0) throw new InvalidOperationException("A saída do retorno já foi iniciada.");

        _watcher = new DefaultOutputWatcher(Wake);
        _worker.Start();
        Wake();
    }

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

    private void Run()
    {
        try
        {
            RunLoop();
        }
        finally
        {
            CloseOutput(); // se o Dispose desistiu de esperar a abertura, quem abriu é quem fecha
        }
    }

    private void RunLoop()
    {
        WaitHandle[] handles = [_signal, _quit.WaitHandle];
        while (WaitHandle.WaitAny(handles) == 0)
        {
            if (_quit.IsSet) return;
            Evaluate();
            if (_quit.Wait(MinEvaluateIntervalMs)) return; // um aviso em rajada não vira laço de abre e fecha
            if (_decision < 0)
            {
                // Leitura falhou e a saída ficou fechada: sem isto só um aviso novo do Windows tentaria de novo, e pode nunca vir.
                if (_quit.Wait(RetryAfterFailureMs)) return;
                Wake();
            }
        }
    }

    private void Evaluate()
    {
        try
        {
            var renders = AudioEndpoints.ListActive(DataFlow.Render);
            var captures = AudioEndpoints.ListActive(DataFlow.Capture);
            var scan = VirtualCable.Scan(renders, captures);
            var defaults = AudioEndpoints.DefaultRenders();
            var decision = VirtualCable.Decide(scan, defaults);
            _decision = (int)decision;

            var summary = $"VB-Cable: CABLE Input {(scan.HasInput ? "encontrado" : "ausente")}, CABLE Output {(scan.HasOutput ? "encontrado" : "ausente")}; nomes com CABLE: {(scan.Names.Count == 0 ? "nenhum" : string.Join(" | ", scan.Names))}; decisão {decision}";
            switch (decision)
            {
                case CableReturnDecision.Play:
                    Report(summary);
                    OpenOutput(scan.Input!.Value);
                    break;
                case CableReturnDecision.RefusedLoop:
                    CloseOutput();
                    Report($"{summary}. {VirtualCable.LoopMessage}");
                    break;
                default:
                    CloseOutput();
                    Report($"{summary}. {VirtualCable.MissingMessage}");
                    break;
            }
        }
        catch (Exception e)
        {
            _decision = -1;
            CloseOutput(); // sem saber o estado dos dispositivos não se toca: o laço é pior que o silêncio
            Report($"não consegui ler os dispositivos, retorno do microfone parado: {e.GetType().Name}: {e.Message}");
        }
    }

    private void OpenOutput(AudioEndpoint input)
    {
        if (_output is not null && string.Equals(_outputId, input.Id, StringComparison.OrdinalIgnoreCase)) return; // já toca nele; o AudioOutput cuida de reabrir

        CloseOutput();
        // O AudioOutput reabre sozinho em parada ou mudança de dispositivo: antes de cada abertura ele relê os três papéis, sem esperar o laço daqui.
        var output = new AudioOutput(Fill, _microphone.Restart, input.Id, () => IsSafeToPlay(input.Id));
        output.StateChanged += (state, message) => Emit($"saída {state}: {message}");
        _outputId = input.Id;
        Volatile.Write(ref _output, output);
        output.Start();
    }

    private static bool IsSafeToPlay(string inputId)
    {
        try
        {
            return !AudioEndpoints.DefaultRenders().Includes(inputId);
        }
        catch (Exception)
        {
            return false; // sem saber o estado dos dispositivos não se toca
        }
    }

    private void CloseOutput()
    {
        var output = Interlocked.Exchange(ref _output, null);
        _outputId = null;
        if (output is null) return;
        try
        {
            output.Dispose();
        }
        catch (Exception)
        {
            // O dispositivo pode já ter sumido; o que importa é não ficar com a saída aberta.
        }

        lock (_levelGate) _level = default;
        Emit("saída no CABLE Input fechada");
    }

    // Thread do WASAPI (AudioOutput). Sem alocação.
    private void Fill(Span<byte> destination, long nowTicks)
    {
        _microphone.Read(destination, nowTicks);
        var level = LevelMeter.Measure(destination);
        lock (_levelGate) _level = level;
    }

    // Só repete a linha quando ela muda: os avisos em rajada do Windows não enchem o console.
    private void Report(string message)
    {
        if (message == _lastReport) return;
        _lastReport = message;
        Emit(message);
    }

    private void Emit(string message)
    {
        try
        {
            Log?.Invoke(message);
        }
        catch (Exception)
        {
            // Um tratador com defeito não pode derrubar o retorno.
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _watcher?.Dispose();
        _quit.Set();
        if (_worker.IsAlive && !_worker.Join(TimeSpan.FromSeconds(5))) return; // worker preso na abertura da saída: ele mesmo fecha ao sair (finally do Run)
        CloseOutput();
        // _signal e _quit ficam sem Dispose: um aviso atrasado do Windows ainda pode chamar Wake.
    }
}

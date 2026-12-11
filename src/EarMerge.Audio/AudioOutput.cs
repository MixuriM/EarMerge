using EarMerge.Core;

namespace EarMerge.Audio;

/// <summary>
/// Dona do <see cref="PcmPlayer"/> (D7): abre a saída, segue a saída padrão do Windows (identificador nulo) ou fica num dispositivo fixo, e reabre quando
/// a saída para por erro, o dispositivo some ou volta, ou o padrão muda. Tudo o que mexe no player roda numa thread própria, nunca no callback de
/// parada do WASAPI nem no do observador, para o <c>Dispose</c> não travar esperando a thread que o chamou.
/// <para>
/// Com o player antigo já liberado ninguém lê os jitter buffers, e <c>beforeReopen</c> reinicia todos eles logo antes do <c>Start</c> do novo (depois de
/// abrir o dispositivo, que leva de dezenas a centenas de ms): sem isso o buffer ficaria com a latência da pausa, que a correção de deriva de um quadro
/// por 10 ms não alcança, porque ela usa o primeiro nível lido como ponto de operação. Sem dispositivo disponível o estado é
/// <see cref="OutputState.NoOutput"/> e o receptor segue recebendo. Reabre só quando o Windows sinaliza (ou o player para), e nunca antes de
/// <see cref="MinReopenIntervalMs"/> da tentativa anterior: um erro que se repete não vira laço quente.
/// </para>
/// </summary>
public sealed class AudioOutput : IReceiverOutput
{
    public const int MinReopenIntervalMs = 500;

    private readonly PcmFill _fill;
    private readonly Action _beforeReopen;
    private readonly string? _deviceId;
    private readonly Func<bool>? _canOpen;
    private readonly AutoResetEvent _signal = new(false);
    private readonly ManualResetEventSlim _quit = new();
    private readonly Thread _worker;
    private DefaultOutputWatcher? _watcher;
    private PcmPlayer? _player;
    private volatile int _state;
    private int _pendingStopped, _pendingChange;
    private string _stopReason = "";
    private volatile int _latencyMs;
    private volatile string? _deviceName;
    private long _reopens;
    private int _started, _disposed;

    /// <param name="fill">Preenche o áudio (o mixer).</param>
    /// <param name="beforeReopen">Chamado com o player novo já aberto e imediatamente antes de ele começar a ler: reiniciar os jitter buffers.</param>
    /// <param name="deviceId">Identificador do dispositivo fixo, ou nulo para seguir a saída padrão.</param>
    /// <param name="canOpen">Se informado, é consultado antes de cada abertura; falso recusa (a saída fica em NoOutput). Para o anti-laço do "CABLE Input".</param>
    public AudioOutput(PcmFill fill, Action beforeReopen, string? deviceId = null, Func<bool>? canOpen = null)
    {
        _canOpen = canOpen;
        _fill = fill;
        _beforeReopen = beforeReopen;
        _deviceId = deviceId;
        _worker = new Thread(Run) { IsBackground = true, Name = "EarMerge.AudioOutput" };
    }

    /// <summary>Mudou o estado da saída; a mensagem diz o motivo ou o dispositivo. Roda na thread da saída, não no callback do WASAPI.</summary>
    public event Action<OutputState, string>? StateChanged;

    public CallbackMeter Meter { get; } = new(System.Diagnostics.Stopwatch.Frequency);

    public OutputState State => (OutputState)_state;

    public bool FollowsDefault => _deviceId is null;

    /// <summary>Latência efetiva do player aberto, ou 0 sem saída.</summary>
    public int LatencyMilliseconds => _latencyMs;

    public string? DeviceName => _deviceName;

    /// <summary>Quantas vezes a saída foi aberta, contando a primeira.</summary>
    public long Opens => Interlocked.Read(ref _reopens);

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Interlocked.Exchange(ref _started, 1) != 0) throw new InvalidOperationException("A saída já foi iniciada.");

        _watcher = new DefaultOutputWatcher(Wake);
        _worker.Start();
        Wake();
    }

    // Só sinaliza (roda na thread do observador): nada de áudio aqui.
    private void Wake()
    {
        Volatile.Write(ref _pendingChange, 1);
        _signal.Set();
    }

    private void OnStopped(PcmPlayer sender, Exception? error)
    {
        if (!ReferenceEquals(sender, Volatile.Read(ref _player))) return;
        _stopReason = error is null ? "a saída parou" : $"a saída parou com erro: {error.GetType().Name}: {error.Message}";
        Volatile.Write(ref _pendingStopped, 1);
        _signal.Set();
    }

    private void Run()
    {
        WaitHandle[] handles = [_signal, _quit.WaitHandle];
        while (WaitHandle.WaitAny(handles) == 0)
        {
            var stopped = Interlocked.Exchange(ref _pendingStopped, 0) == 1;
            var change = Interlocked.Exchange(ref _pendingChange, 0) == 1;
            if (stopped || change)
            {
                var trigger = stopped ? OutputTrigger.Stopped : OutputTrigger.DeviceChange;
                var current = Volatile.Read(ref _player);
                var defaultId = FollowsDefault ? TryDefaultId() : null;
                if (OutputReopenPolicy.ShouldReopen(trigger, FollowsDefault, State, current?.DeviceId, defaultId))
                    Reopen(stopped ? _stopReason : "mudança de dispositivo");
            }

            if (_quit.Wait(MinReopenIntervalMs)) return;
        }
    }

    private static string? TryDefaultId()
    {
        try
        {
            return OutputDeviceInfo.Resolve().Id;
        }
        catch (Exception)
        {
            return null; // sem saída padrão agora
        }
    }

    private void Reopen(string reason)
    {
        var old = Interlocked.Exchange(ref _player, null);
        if (old is not null)
        {
            try
            {
                old.Dispose();
            }
            catch (Exception)
            {
                // O dispositivo pode já ter sumido; o que importa é não ficar com o player antigo.
            }

            _latencyMs = 0;
            _deviceName = null;
            SetState(OutputState.NoOutput, $"saída fechada: {reason}");
        }

        try
        {
            if (_canOpen is not null && !_canOpen()) throw new InvalidOperationException("abertura recusada (anti-laço)");
            var player = PcmPlayer.Create(_fill, Meter, _deviceId);
            player.Stopped += error => OnStopped(player, error);
            Volatile.Write(ref _player, player);
            _latencyMs = player.LatencyMilliseconds; // guardados aqui: ler do player de outra thread pegaria um objeto já liberado
            _deviceName = player.DeviceName;
            _beforeReopen();
            player.Start();
            Interlocked.Increment(ref _reopens);
            SetState(OutputState.Playing, $"{player.DeviceName}, latência efetiva {player.LatencyMilliseconds} ms");
        }
        catch (Exception e)
        {
            var failed = Interlocked.Exchange(ref _player, null);
            failed?.Dispose();
            _latencyMs = 0;
            _deviceName = null;
            SetState(OutputState.NoOutput, $"sem saída: {e.GetType().Name}: {e.Message}");
        }
    }

    private void SetState(OutputState state, string message)
    {
        _state = (int)state;
        StateChanged?.Invoke(state, message);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _watcher?.Dispose();
        _quit.Set();
        if (_started != 0 && !_worker.Join(TimeSpan.FromSeconds(3))) return; // worker preso na abertura: não descartar o que ele ainda espera
        Interlocked.Exchange(ref _player, null)?.Dispose();
        _signal.Dispose();
        _quit.Dispose();
    }
}

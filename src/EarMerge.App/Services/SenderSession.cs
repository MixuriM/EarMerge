using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.App.Services;

public enum SenderSessionState { Stopped, Starting, Running, Error }

public enum SenderError { None, SocketFailed, CaptureOpenFailed, CaptureStopped, Other }

/// <summary>Captura do áudio do sistema, como a sessão a vê (o <c>SystemAudioCapture</c> a implementa por <see cref="SystemCaptureAdapter"/>); os testes usam um falso e nenhum abre dispositivo.</summary>
public interface ISenderCapture : IDisposable
{
    /// <summary>Roda na thread de captura. O span só vale durante a chamada.</summary>
    event AudioDataHandler? DataAvailable;

    /// <summary>A captura parou. A exceção é nula quando foi a pedido (<see cref="Stop"/>).</summary>
    event Action<Exception?>? Stopped;

    void Start();

    void Stop();
}

/// <summary>Retorno do microfone no "CABLE Input", como a sessão o vê (o <c>MicrophoneReturnPlayback</c> por <see cref="MicrophonePlaybackAdapter"/>).</summary>
public interface ISenderPlayback : IDisposable
{
    CableReturnDecision? Decision { get; }

    OutputState? OutputState { get; }

    Level Level { get; }

    event Action<string>? Log;

    void Start();
}

/// <summary>As peças que tocam o Windows, trocáveis nos testes. O soquete, o ping e o rastreador de RTT são reais (o destino de teste é 127.0.0.1).</summary>
/// <param name="CreateCapture">Abre a captura por processo (assíncrona).</param>
/// <param name="CreateGuard">Cria a guarda do mudo; recebe o registro de log da sessão.</param>
/// <param name="WatchOutput">Observa a saída padrão e chama o argumento quando ela muda (thread própria do observador).</param>
/// <param name="CreatePlayback">Cria o retorno do microfone sobre o buffer do <see cref="UdpAudioSender"/> da execução atual.</param>
public sealed record SenderParts(
    Func<Task<ISenderCapture>> CreateCapture,
    Func<Action<string>, OutputMuteGuard> CreateGuard,
    Func<Action, IDisposable> WatchOutput,
    Func<UdpAudioSender, ISenderPlayback> CreatePlayback);

/// <summary>
/// Sessão do emissor (Etapa 6, parte 3a, D1 e D2): monta e descarta tudo o que <c>tools/SenderTest</c> monta. Iniciar devolve o mudo que uma queda deixou, abre o soquete (IP e porta da tela),
/// o ping com o nome da máquina e o rastreador de RTT, abre e inicia a captura, SÓ DEPOIS silencia a saída local (<see cref="OutputMuteGuard"/>), liga o observador da saída padrão e inicia o ping.
/// Parar e <see cref="Dispose"/> são idempotentes e começam por devolver o mudo (e fechar a guarda, para o observador não silenciar de novo): o som volta na hora mesmo que um descarte seguinte
/// demore ou falhe. Depois fecham o retorno do microfone (antes do soquete), o observador, a captura, o ping e o soquete. Falha em qualquer peça descarta o que já existia, devolve o mudo e vira
/// <see cref="SenderSessionState.Error"/> com o motivo, nunca exceção para a tela. Captura que para sozinha é percebida por <see cref="Poll"/> (thread da interface), não pelo evento (thread de captura).
/// <para>
/// Chamar só da thread da interface, exceto <see cref="EmergencyRestore"/>, que pode vir de qualquer thread (saída do app, exceção não tratada, fim de sessão do Windows). O descarte do
/// retorno do microfone espera a thread dele (até 5 s) na thread da interface, como o receptor.
/// </para>
/// </summary>
public sealed class SenderSession : IDisposable
{
    private const int MaxLogLines = 100;

    private sealed class Run
    {
        public OutputMuteGuard? Guard;
        public UdpAudioSender? Sender;
        public RttTracker? Rtt;
        public ControlPinger? Pinger;
        public ISenderCapture? Capture;
        public SenderPipeline? Pipeline;
        public IDisposable? Watcher;
        public ISenderPlayback? Playback;
        public bool MuteEngaged;
        public int CaptureStopped; // 0 em andamento, 1 parou (escrito na thread de captura)
        public volatile string CaptureStopDetail = "";
        public Action<Exception?>? StoppedHandler;
        public AudioDataHandler? DataHandler;
    }

    private readonly SenderParts _parts;
    private readonly Lock _logGate = new();
    private readonly List<string> _log = [];
    private volatile Run? _live;   // a execução que existe (iniciando ou rodando), para a restauração de emergência
    private Run? _running;
    private int _attempt;
    private volatile int _state;
    private volatile int _error;
    private volatile string _errorDetail = "";
    private volatile string? _microphoneError;
    private int _unrestored;
    private IReadOnlyList<PendingMute> _unrestoredDevices = [];
    private long _lastSent, _lastErrors;
    private bool _disposed;

    private readonly Action<Action>? _post;

    /// <param name="parts">As peças que tocam o Windows.</param>
    /// <param name="post">Agenda uma ação na thread da interface. A captura que cai chama <see cref="Poll"/> por aqui, então o mudo volta mesmo com a tela Enviar fora de vista (a página só atualiza visível). Sem ele, só o <see cref="Poll"/> da tela percebe a queda.</param>
    public SenderSession(SenderParts parts, Action<Action>? post = null)
    {
        _parts = parts;
        _post = post;
    }

    public SenderSessionState State => (SenderSessionState)_state;

    public SenderError Error => (SenderError)_error;

    /// <summary>Mensagem técnica do erro, para diagnóstico. A tela mostra o texto pelo <see cref="Error"/>.</summary>
    public string ErrorDetail => _errorDetail;

    /// <summary>A saída local ficou silenciada nesta execução. Falso quer dizer que a guarda NÃO conseguiu (sem saída padrão, arquivo de pendências ou mudo do dispositivo com falha; o motivo está em <see cref="Log"/>). Saída que já estava muda conta como verdadeiro.</summary>
    public bool MuteEngaged => _running?.MuteEngaged ?? false;

    /// <summary>Pendências do mudo que NÃO foram devolvidas na última restauração (dispositivo ausente ou falha). Fora de zero, o som pode continuar mudo: a tela avisa.</summary>
    public int UnrestoredMutes => Volatile.Read(ref _unrestored);

    /// <summary>As pendências de <see cref="UnrestoredMutes"/> com o nome legível e se o dispositivo está desligado (aguardando voltar). Vazio quando a causa é desconhecida (arquivo ilegível, exceção).</summary>
    public IReadOnlyList<PendingMute> UnrestoredDevices => Volatile.Read(ref _unrestoredDevices);

    /// <summary>
    /// Tenta devolver de novo o mudo pendente, para quando um dispositivo ausente volta com o app aberto e parado. Não faz nada sem pendência ou com envio em curso (a guarda do envio
    /// já cuida disso, e duas guardas mexendo no mesmo arquivo ao mesmo tempo é o que se evita). Chamar da thread da interface, a mesma do início do envio.
    /// </summary>
    public int RetryPendingMutes()
    {
        if (UnrestoredMutes == 0 || State is SenderSessionState.Starting or SenderSessionState.Running) return UnrestoredMutes;
        return Restore(null);
    }

    /// <summary>
    /// Apaga a pendência SEM mexer no mudo, a pedido do usuário (saída que ele não vai mais usar). Recusa com envio em curso: aquela entrada é a do dispositivo silenciado agora.
    /// Devolve quantas pendências continuam. Nunca lança exceção.
    /// </summary>
    public int ForgetPendingMutes()
    {
        if (State is SenderSessionState.Starting or SenderSessionState.Running) return UnrestoredMutes;
        try
        {
            var guard = _parts.CreateGuard(AddLog);
            return Record(guard, guard.ForgetAll());
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            AddLog($"AVISO: falha ao esquecer a pendência do mudo: {e.GetType().Name}: {e.Message}");
            return UnrestoredMutes;
        }
    }

    private int Record(OutputMuteGuard guard, int left)
    {
        Volatile.Write(ref _unrestored, left);
        Volatile.Write(ref _unrestoredDevices, left == 0 ? [] : guard.Unrestored());
        return left;
    }

    /// <summary>Texto do erro ao ativar o retorno do microfone, ou nulo.</summary>
    public string? MicrophoneError => _microphoneError;

    public UdpAudioSender? Sender => _running?.Sender;

    public RttTracker? Rtt => _running?.Rtt;

    public SenderPipeline? Pipeline => _running?.Pipeline;

    /// <summary>O retorno do microfone está ativo (a saída no "CABLE Input" pode estar aberta ou recusada).</summary>
    public ISenderPlayback? Playback => _running?.Playback;

    /// <summary>Pacotes enviados: da execução atual, ou da última que parou ("enviados antes de parar").</summary>
    public long Sent => _running?.Sender?.Sent ?? Volatile.Read(ref _lastSent);

    public long SendErrors => _running?.Sender?.Errors ?? Volatile.Read(ref _lastErrors);

    public SocketError LastSendError => _running?.Sender?.LastError ?? SocketError.Success;

    /// <summary>Linhas de registro (mudo, retorno do microfone), as últimas <see cref="MaxLogLines"/>, para o relatório de diagnóstico da parte 3b.</summary>
    public IReadOnlyList<string> Log
    {
        get
        {
            lock (_logGate) return [.. _log];
        }
    }

    /// <summary>O estado mudou (iniciando, rodando, parou ou falhou). Roda na thread que chamou.</summary>
    public event Action? StateChanged;

    /// <summary>Cada linha de <see cref="Log"/> também sai aqui, sem a hora, para o log em arquivo. Pode vir de qualquer thread.</summary>
    public event Action<string>? LogLine;

    /// <summary>
    /// Na abertura do app (D2): devolve o que uma queda anterior deixou no arquivo de pendências, antes de qualquer envio. Devolve quantas pendências continuam.
    /// Nunca lança exceção: falha vira o número de pendências e linha de registro.
    /// </summary>
    public int RestorePendingOnStartup() => Restore(null);

    /// <summary>
    /// Devolve o mudo de qualquer thread, para a saída do app, a exceção não tratada e o fim da sessão do Windows (D2). Usa a guarda da execução atual ou, sem ela, uma nova que lê
    /// o arquivo de pendências, então também devolve o que está só em disco. Não descarta mais nada: o encerramento do app cuida do resto.
    /// </summary>
    public int EmergencyRestore() => Restore(_live?.Guard);

    private int Restore(OutputMuteGuard? existing)
    {
        try
        {
            var guard = existing ?? _parts.CreateGuard(AddLog);
            return Record(guard, guard.Release());
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            AddLog($"AVISO: falha ao devolver o mudo: {e.GetType().Name}: {e.Message}");
            Volatile.Write(ref _unrestored, 1);
            Volatile.Write(ref _unrestoredDevices, []);
            return 1;
        }
    }

    public async Task StartAsync(IPAddress address, int port)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (State is SenderSessionState.Starting or SenderSessionState.Running) return;

        var attempt = ++_attempt;
        var run = new Run();
        _live = run;
        _microphoneError = null;
        SetState(SenderSessionState.Starting, SenderError.None, "");

        var failure = SenderError.Other;
        try
        {
            // D1: antes de qualquer outra coisa, devolve o que uma queda anterior deixou.
            run.Guard = _parts.CreateGuard(AddLog);
            Record(run.Guard, run.Guard.RestorePending());

            failure = SenderError.SocketFailed;
            run.Sender = new UdpAudioSender(address, port);
            run.Rtt = new RttTracker(Stopwatch.Frequency);
            run.Pinger = new ControlPinger(run.Sender, run.Rtt, name: Environment.MachineName);

            failure = SenderError.CaptureOpenFailed;
            run.Capture = await _parts.CreateCapture();
            if (attempt != _attempt || _disposed)
            {
                // Parar (ou fechar) enquanto a captura abria: nada foi silenciado. Não devolve o mudo: outra execução já pode ter silenciado e a pendência em disco é dela.
                Teardown(run, releaseMute: false);
                return;
            }

            run.Pipeline = new SenderPipeline(run.Sender);
            run.DataHandler = run.Pipeline.OnData;
            run.StoppedHandler = e =>
            {
                run.CaptureStopDetail = e is null ? "parou sozinha, sem erro" : $"{e.GetType().Name}: {e.Message}";
                Volatile.Write(ref run.CaptureStopped, 1);
                _post?.Invoke(Poll);
            };
            run.Capture.DataAvailable += run.DataHandler;
            run.Capture.Stopped += run.StoppedHandler;
            run.Capture.Start();

            // D9 da Etapa 2: só silencia depois de a captura ter iniciado. A partir daqui toda saída passa pelo Teardown, que devolve o mudo.
            failure = SenderError.Other;
            run.MuteEngaged = run.Guard.Engage();
            run.Watcher = _parts.WatchOutput(run.Guard.OnDefaultChanged);
            run.Pinger.Start(); // também liga a recepção no soquete do áudio, por onde o canal 2 chega

            _running = run;
            SetState(SenderSessionState.Running, SenderError.None, "");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Teardown(run);
            if (attempt == _attempt && !_disposed) SetState(SenderSessionState.Error, failure, $"{e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>Chamar da thread da interface a cada atualização: percebe a captura que parou sozinha, para tudo, devolve o mudo e vira erro.</summary>
    public void Poll()
    {
        if (_running is not { } run || Volatile.Read(ref run.CaptureStopped) == 0) return;
        _running = null;
        var detail = run.CaptureStopDetail;
        Teardown(run);
        SetState(SenderSessionState.Error, SenderError.CaptureStopped, detail);
    }

    public void Stop()
    {
        _attempt++; // um Start que ainda espera a captura abrir se descarta sozinho
        _microphoneError = null;
        var run = _running;
        _running = null;
        if (run is not null) Teardown(run);
        else if (State is not (SenderSessionState.Starting or SenderSessionState.Error)) return;

        SetState(SenderSessionState.Stopped, SenderError.None, "");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _attempt++;
        var run = _running;
        _running = null;
        if (run is not null) Teardown(run);
        else if (_live is { } starting) Teardown(starting);
        else Restore(null); // nenhuma execução: ainda assim devolve o que estiver em disco
    }

    /// <summary>Liga o retorno do microfone no "CABLE Input". Só com o envio rodando. Falso se não deu (o motivo fica em <see cref="MicrophoneError"/>).</summary>
    public bool StartMicrophone()
    {
        var run = _running;
        if (run?.Sender is not { } sender) return false;
        if (run.Playback is not null) return true;
        _microphoneError = null;
        ISenderPlayback? playback = null;
        try
        {
            playback = _parts.CreatePlayback(sender);
            playback.Log += AddLog;
            run.Playback = playback;
            playback.Start();
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            run.Playback = null;
            _microphoneError = $"{e.GetType().Name}: {e.Message}";
            AddLog($"não consegui ativar o retorno do microfone: {_microphoneError}");
            TryDispose(playback);
            return false;
        }
    }

    public void StopMicrophone()
    {
        if (_running is not { } run || run.Playback is not { } playback) return;
        run.Playback = null;
        TryDispose(playback);
    }

    // O mudo volta PRIMEIRO e a guarda fecha (o observador não silencia de novo): o som do notebook retorna na hora, mesmo que um descarte seguinte demore ou falhe.
    // Depois, a ordem do SenderTest: retorno do microfone (antes do soquete), observador, captura (que escreve no soquete), ping e soquete.
    private void Teardown(Run run, bool releaseMute = true)
    {
        if (ReferenceEquals(_live, run)) _live = null;

        if (releaseMute && run.Guard is not null)
        {
            try
            {
                var left = Record(run.Guard, run.Guard.Release());
                if (left > 0) AddLog($"ATENÇÃO: {left} pendência(s) do mudo não restaurada(s).");
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Volatile.Write(ref _unrestored, 1);
                Volatile.Write(ref _unrestoredDevices, []);
                AddLog($"AVISO: falha ao devolver o mudo: {e.GetType().Name}: {e.Message}");
            }
        }

        TryDispose(run.Playback);
        run.Playback = null;
        TryDispose(run.Watcher);

        if (run.Capture is { } capture)
        {
            // Os eventos saem antes do Stop: parar a pedido não pode parecer captura que caiu.
            if (run.DataHandler is not null) capture.DataAvailable -= run.DataHandler;
            if (run.StoppedHandler is not null) capture.Stopped -= run.StoppedHandler;
            try
            {
                capture.Stop();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Captura que já caiu ou nunca iniciou: o Dispose abaixo solta o que restar.
                AddLog($"AVISO: falha ao parar a captura: {e.GetType().Name}: {e.Message}");
            }

            TryDispose(capture);
        }

        TryDispose(run.Pinger);
        if (run.Sender is { } sender)
        {
            Volatile.Write(ref _lastSent, sender.Sent);
            Volatile.Write(ref _lastErrors, sender.Errors);
        }

        TryDispose(run.Sender);
    }

    private void TryDispose(IDisposable? item)
    {
        try
        {
            item?.Dispose();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            AddLog($"AVISO: falha ao descartar {item?.GetType().Name}: {e.GetType().Name}: {e.Message}");
        }
    }

    private void AddLog(string line)
    {
        lock (_logGate)
        {
            _log.Add($"{DateTime.Now:HH:mm:ss} {line}");
            if (_log.Count > MaxLogLines) _log.RemoveAt(0);
        }

        LogLine?.Invoke(line); // fora do lock: o tratador (o log em arquivo) só enfileira
    }

    private void SetState(SenderSessionState state, SenderError error, string detail)
    {
        _error = (int)error;
        _errorDetail = detail;
        if (state == SenderSessionState.Error) AddLog($"erro {error}: {detail}");
        else if (state == SenderSessionState.Running) LogLine?.Invoke("envio iniciado");
        else if (state == SenderSessionState.Stopped) LogLine?.Invoke("envio parado");
        _state = (int)state;
        StateChanged?.Invoke();
    }
}

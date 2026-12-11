using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

// Emissor da Etapa 2. Não faz parte do app.
// Uso: SenderTest <ip do receptor> [porta] [--segundos N] [--sem-mudo] [--mic] [--mic-alvo-ms N]   (Ctrl+C para parar; --segundos para depois de N segundos, útil em roteiro)
//      SenderTest --restaurar   (só devolve o mudo pendente e sai, sem IP)
// Captura o áudio do sistema por processo (D1), monta blocos de 5 ms e envia por UDP. Ocioso (500 ms de silêncio) não envia.
// NUNCA rode junto do ReceiverTest com áudio na mesma máquina: a captura pegaria a saída do receptor e formaria laço.
// Por padrão silencia a saída padrão pelo MUDO do dispositivo (nunca volume, nunca troca o dispositivo padrão) depois que a captura inicia,
// com o estado original gravado em %LOCALAPPDATA%\EarMerge\mudo-pendente.json antes de silenciar, e devolve ao parar, fechar a janela ou na próxima abertura.
// --sem-mudo não toca em mudo nenhum, como na parte 1. Uma instância por vez (mutex).
// Etapa 3, parte 3: envia 1 ping por segundo pelo MESMO soquete do áudio e mostra o RTT medido (relógio do emissor) e a metade dele, a estimativa da rede.
// Sem eco (firewall, receptor sem canal de controle) o RTT fica "não medido": o áudio segue igual.
// Etapa 4, parte 2: --mic (desligado por padrão) toca o microfone de retorno que o receptor manda (canal 2) no dispositivo "CABLE Input" do VB-Cable, por id fixo,
// e a cada segundo imprime decisão do anti-laço, estado e latência efetiva da saída, nível e contadores do jitter buffer do microfone. Recusa tocar se o "CABLE Input"
// for a saída padrão do Windows em qualquer papel (laço), e volta a tocar quando deixar de ser. Sem VB-Cable só avisa e o resto roda. Nunca muda o dispositivo padrão.
// --mic-alvo-ms N (de 5 a 200, padrão 20) é o atraso alvo do jitter buffer do microfone: a captura real pode entregar blocos em rajada e 20 ms pode não bastar (não medido).
// A chave do microfone é ligada no receptor (ReceiverTest --mic, teclas 1 a 8): sem ela nada chega. Ouça o "CABLE Output" no app de som do Windows ou numa chamada.
// "Escutar este dispositivo" no "CABLE Output" e escolher o "CABLE Input" como alto-falante dentro de um aplicativo formam laço que o código não detecta.

Console.OutputEncoding = System.Text.Encoding.UTF8;

var maxSeconds = 0;
bool noMute = false, restoreOnly = false, micOn = false;
var micTargetMs = UdpAudioSender.MicrophoneTargetMs;
var micTargetGiven = false;
var positional = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--segundos" && i + 1 < args.Length && int.TryParse(args[i + 1], out maxSeconds) && maxSeconds > 0) i++;
    else if (args[i] == "--sem-mudo") noMute = true;
    else if (args[i] == "--restaurar") restoreOnly = true;
    else if (args[i] == "--mic") micOn = true;
    else if (args[i] == "--mic-alvo-ms" && i + 1 < args.Length && int.TryParse(args[i + 1], out micTargetMs) && micTargetMs is >= JitterBuffer.MinTargetMs and <= JitterBuffer.MaxTargetMs)
    {
        micTargetGiven = true;
        i++;
    }
    else positional.Add(args[i]);
}

const string Usage = "uso: SenderTest <ip do receptor> [porta] [--segundos N] [--sem-mudo] [--mic] [--mic-alvo-ms N (de 5 a 200, padrão 20)]   ou   SenderTest --restaurar";
var portNumber = PacketHeader.DefaultPort;
IPAddress address = IPAddress.None;
if (restoreOnly)
{
    if (positional.Count > 0 || noMute || maxSeconds > 0 || micOn || micTargetGiven)
    {
        Console.WriteLine(Usage);
        return 2;
    }
}
else if (positional.Count is < 1 or > 2 || (micTargetGiven && !micOn) || !IPAddress.TryParse(positional[0], out address!)
    || (positional.Count > 1 && (!int.TryParse(positional[1], out portNumber) || portNumber is < 1 or > 65535)))
{
    Console.WriteLine(Usage);
    return 2;
}

// D11: uma instância por vez, inclusive no --restaurar (para não tirar o mudo de uma execução ativa).
// Mutex abandonado = a instância anterior foi morta à força: este processo passa a ser o dono e restaura na abertura.
using var instance = new Mutex(false, "Global\\EarMerge.SenderTest");
try
{
    if (!instance.WaitOne(0))
    {
        Console.WriteLine("já existe outro SenderTest rodando nesta máquina. Pare-o antes (Ctrl+C na janela dele).");
        return 2;
    }
}
catch (AbandonedMutexException)
{
}

var muteLog = (string line) => Console.WriteLine($"[mudo] {line}");
var mutePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarMerge", "mudo-pendente.json");
var guard = new OutputMuteGuard(new CoreAudioMuteDevices(), new FilePendingMuteStore(mutePath), muteLog);

if (restoreOnly)
{
    Console.WriteLine($"arquivo de pendências: {mutePath}");
    var left = guard.Release();
    Console.WriteLine(left == 0 ? "[mudo] nada pendente (ou tudo restaurado)" : $"[mudo] ainda pendentes: {left} (dispositivo ausente ou falha ao restaurar)");
    return left == 0 ? 0 : 1;
}

// D8: restaura em Ctrl+C (abaixo), fechar a janela (SIGHUP = CTRL_CLOSE_EVENT), SIGTERM, saída do processo e exceção não tratada.
// O .NET 10 não dispara ProcessExit nos sinais de fechamento do console, por isso o registro explícito. Release é idempotente e travado.
using var onClose = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => guard.Release());
using var onTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => guard.Release());
AppDomain.CurrentDomain.ProcessExit += (_, _) => guard.Release();
AppDomain.CurrentDomain.UnhandledException += (_, _) => guard.Release();

if (!noMute)
{
    // D4: antes de qualquer outra coisa, devolve o que uma queda anterior deixou.
    var pending = guard.RestorePending();
    if (pending > 0) Console.WriteLine($"[mudo] ainda pendentes na abertura: {pending} (dispositivo ausente?); arquivo: {mutePath}");
}

UdpAudioSender sender;
try
{
    sender = new UdpAudioSender(address, portNumber, micTargetMs);
}
catch (Exception e) when (e is ArgumentException or System.Net.Sockets.SocketException)
{
    Console.WriteLine($"não consegui abrir o soquete de envio: {e.GetType().Name}: {e.Message}");
    return 2;
}

using var _ = sender;
var rtt = new RttTracker(Stopwatch.Frequency);
using var pinger = new ControlPinger(sender, rtt, name: Environment.MachineName);

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
Console.WriteLine($"destino: {address}:{portNumber}, formato: {PacketHeader.SupportedSampleRate} Hz, {PacketHeader.SupportedChannels} canais, PCM 16 bits, blocos de {PcmBlockFragmenter.BlockBytes} bytes (5 ms)");
Console.WriteLine("não rode o receptor com áudio nesta máquina (laço). Ctrl+C para parar.");
Console.WriteLine(noMute ? "mudo: DESLIGADO (--sem-mudo)" : $"mudo: ligado, pendências em {mutePath}");
Console.WriteLine(micOn
    ? $"retorno do microfone: LIGADO (--mic), saída no CABLE Input por id fixo, latência pedida {PcmPlayer.RequestedLatencyMilliseconds} ms, alvo do jitter buffer {micTargetMs} ms"
    : "retorno do microfone: desligado (use --mic)");

SystemAudioCapture capture;
try
{
    capture = await SystemAudioCapture.CreateAsync();
}
catch (Exception e)
{
    Console.WriteLine($"não consegui abrir a captura por processo: {e.GetType().Name}: {e.Message}");
    return 1;
}

using var __ = capture;
var state = new SenderState(sender);
var stopped = new ManualResetEventSlim();
Exception? failure = null;
capture.DataAvailable += state.OnData;
capture.Stopped += e => { failure = e; stopped.Set(); };

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

var process = Process.GetCurrentProcess();
var cpuStart = process.TotalProcessorTime;
var start = Stopwatch.GetTimestamp();
try
{
    capture.Start();
}
catch (Exception e)
{
    Console.WriteLine($"não consegui iniciar a captura: {e.GetType().Name}: {e.Message}");
    return 1;
}

// D9: só silencia depois de a captura ter iniciado. A partir daqui todo caminho de saída passa pelo finally.
DefaultOutputWatcher? watcher = null;
MicrophoneReturnPlayback? playback = null;
try
{
    if (!noMute)
    {
        guard.Engage();
        watcher = new DefaultOutputWatcher(guard.OnDefaultChanged);
    }

    pinger.Start(); // também liga a recepção no soquete do áudio, por onde o canal 2 chega
    if (micOn)
    {
        playback = new MicrophoneReturnPlayback(sender.Microphone);
        playback.Log += message => Console.WriteLine($"[retorno] {message}");
        playback.Start();
    }

    WaitHandle[] stopHandles = [cancel.Token.WaitHandle, stopped.WaitHandle];
    long lastSent = 0, lastErrors = 0;
    for (var t = 1; ; t++)
    {
        var remainingMs = (start + t * Stopwatch.Frequency - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
        if (WaitHandle.WaitAny(stopHandles, (int)Math.Max(remainingMs, 0)) != WaitHandle.WaitTimeout) break;

        var sent = sender.Sent;
        var errors = sender.Errors;
        Console.WriteLine($"t={t} s: enviados {sent - lastSent}, erros de envio {errors - lastErrors}{(errors > lastErrors ? $" ({sender.LastError})" : "")}, {(state.IsIdle ? "ocioso" : "ativo")}, RTT {FormatMs(rtt.LastRttMs)} (metade {FormatMs(rtt.LastRttMs / 2)}, estimativa da rede), ecos {rtt.EchoesReceived}/{rtt.PingsSent}");
        if (playback is not null)
        {
            var mic = sender.Microphone.GetSnapshot(Stopwatch.GetTimestamp(), playback.LatencyMilliseconds, null);
            Console.WriteLine($"    retorno: decisão {(playback.Decision?.ToString() ?? "não avaliada")}, saída {(playback.OutputState?.ToString() ?? "fechada")}, latência efetiva {playback.LatencyMilliseconds} ms (pedida {PcmPlayer.RequestedLatencyMilliseconds}), nível pico {playback.Level.Peak:F2}; buffer do microfone: recebidos {mic.Received}, perdidos {mic.Lost}, fora de ordem {mic.OutOfOrder}, atrasados {mic.LateDiscarded}, esvaziamentos {mic.Underruns}, transbordamentos {mic.Overflows}, deriva -{mic.DriftDrops}/+{mic.DriftRepeats}, atraso do buffer {mic.BufferDelayMs:F1} ms, estado {mic.State}");
        }

        lastSent = sent;
        lastErrors = errors;
        if (maxSeconds > 0 && t >= maxSeconds) break;
    }

    var stopTimestamp = Stopwatch.GetTimestamp();
    var endedByError = stopped.IsSet;
    if (!endedByError)
    {
        capture.Stop();
        stopped.Wait(2000);
    }

    process.Refresh();
    var cpuSeconds = (process.TotalProcessorTime - cpuStart).TotalSeconds;
    var clockSeconds = (stopTimestamp - start) / (double)Stopwatch.Frequency;

    if (failure is not null)
        Console.WriteLine($"a captura terminou com erro aos {clockSeconds:F1} s: {failure.GetType().Name}: {failure.Message}");
    else if (endedByError)
        Console.WriteLine($"a captura parou sozinha, sem erro, aos {clockSeconds:F1} s");

    Console.WriteLine("--- resumo ---");
    Console.WriteLine($"duração: {clockSeconds:F2} s");
    Console.WriteLine($"blocos capturados: {state.Blocks} ({state.Blocks / clockSeconds:F1} por segundo), enviados: {sender.Sent}, não enviados por ociosidade: {state.SkippedIdle}");
    Console.WriteLine($"erros de envio: {sender.Errors}" + (sender.Errors > 0 ? $" (último código do soquete: {sender.LastError})" : ""));
    Console.WriteLine($"controle: pings enviados {rtt.PingsSent}, ecos recebidos {rtt.EchoesReceived}, descartados {rtt.Discarded}, inválidos {pinger.InvalidEchoes}, descartados na recepção {sender.DiscardedReceived}; RTT último {FormatMs(rtt.LastRttMs)}, média {FormatMs(rtt.AverageRttMs)} (metade da média {FormatMs(rtt.AverageRttMs / 2)})");
    if (playback is not null)
    {
        var mic = sender.Microphone.GetSnapshot(Stopwatch.GetTimestamp(), playback.LatencyMilliseconds, null);
        Console.WriteLine($"retorno do microfone (canal 2, alvo {micTargetMs} ms): pacotes aceitos {sender.MicrophoneReceivedCount}, descartados de outra origem ou inválidos {sender.DiscardedReceived}, recebidos {mic.Received}, perdidos {mic.Lost}, fora de ordem {mic.OutOfOrder}, duplicados {mic.Duplicates}, atrasados {mic.LateDiscarded}, esvaziamentos {mic.Underruns}, transbordamentos {mic.Overflows}, ressincronizações {mic.Resyncs}, deriva -{mic.DriftDrops}/+{mic.DriftRepeats}; decisão {(playback.Decision?.ToString() ?? "não avaliada")}, saída {(playback.OutputState?.ToString() ?? "fechada")}");
    }

    Console.WriteLine($"CPU do processo inteiro: {cpuSeconds / clockSeconds * 100:F2}% de um núcleo ({cpuSeconds:F3} s de CPU em {clockSeconds:F2} s)");

    return failure is null && !endedByError ? 0 : 1;
}
finally
{
    playback?.Dispose(); // fecha a saída do CABLE Input antes do soquete
    watcher?.Dispose();
    if (!noMute)
    {
        var left = guard.Release();
        if (left > 0) Console.WriteLine($"[mudo] ATENÇÃO: {left} pendência(s) não restaurada(s). Rode: SenderTest --restaurar. Arquivo: {mutePath}");
    }
}

static string FormatMs(double? ms) => ms is null ? "não medido" : $"{ms.Value:F2} ms";

// Escrito só pela thread de captura. A thread principal lê os contadores por Volatile. Nada aloca, bloqueia nem faz E/S por bloco.
sealed class SenderState
{
    private readonly PcmBlockFragmenter _fragmenter;
    private readonly SilenceDetector _silence = new();
    private readonly PacketBuilder _builder = new(PacketChannel.System);
    private readonly UdpAudioSender _sender;
    private readonly byte[] _packet = new byte[PacketBuilder.MaxPacketBytes];
    private long _blocks, _skippedIdle;
    private int _idle;

    public SenderState(UdpAudioSender sender)
    {
        _sender = sender;
        _fragmenter = new PcmBlockFragmenter(OnBlock);
    }

    public long Blocks => Volatile.Read(ref _blocks);
    public long SkippedIdle => Volatile.Read(ref _skippedIdle);
    public bool IsIdle => Volatile.Read(ref _idle) == 1;

    public void OnData(ReadOnlySpan<float> samples, bool flaggedSilent) => _fragmenter.Write(samples);

    private void OnBlock(ReadOnlySpan<byte> block)
    {
        var idle = _silence.Process(block);
        Volatile.Write(ref _idle, idle ? 1 : 0);
        if (idle)
        {
            _builder.SkipBlock();
            Volatile.Write(ref _skippedIdle, _skippedIdle + 1);
        }
        else
        {
            if (!_sender.Send(_packet.AsSpan(0, _builder.Build(block, _packet))))
                _builder.UndoSequence();
        }

        Volatile.Write(ref _blocks, _blocks + 1);
    }
}

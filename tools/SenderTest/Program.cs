using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

// Emissor da Etapa 2. Não faz parte do app.
// Uso: SenderTest <ip do receptor> [porta] [--segundos N]   (Ctrl+C para parar; --segundos para depois de N segundos, útil em roteiro)
// Captura o áudio do sistema por processo (D1), monta blocos de 5 ms e envia por UDP. Ocioso (500 ms de silêncio) não envia.
// NUNCA rode junto do ReceiverTest com áudio na mesma máquina: a captura pegaria a saída do receptor e formaria laço.
// Mudo, volume e dispositivo padrão do Windows nunca são alterados.

Console.OutputEncoding = System.Text.Encoding.UTF8;

var maxSeconds = 0;
var positional = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--segundos" && i + 1 < args.Length && int.TryParse(args[i + 1], out maxSeconds) && maxSeconds > 0) i++;
    else positional.Add(args[i]);
}

var portNumber = PacketHeader.DefaultPort;
if (positional.Count is < 1 or > 2 || !IPAddress.TryParse(positional[0], out var address)
    || (positional.Count > 1 && (!int.TryParse(positional[1], out portNumber) || portNumber is < 1 or > 65535)))
{
    Console.WriteLine("uso: SenderTest <ip do receptor> [porta] [--segundos N]");
    return 2;
}

UdpAudioSender sender;
try
{
    sender = new UdpAudioSender(address, portNumber);
}
catch (Exception e) when (e is ArgumentException or System.Net.Sockets.SocketException)
{
    Console.WriteLine($"não consegui abrir o soquete de envio: {e.GetType().Name}: {e.Message}");
    return 2;
}

using var _ = sender;

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
Console.WriteLine($"destino: {address}:{portNumber}, formato: {PacketHeader.SupportedSampleRate} Hz, {PacketHeader.SupportedChannels} canais, PCM 16 bits, blocos de {PcmBlockFragmenter.BlockBytes} bytes (5 ms)");
Console.WriteLine("não rode o receptor com áudio nesta máquina (laço). Ctrl+C para parar.");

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

WaitHandle[] stopHandles = [cancel.Token.WaitHandle, stopped.WaitHandle];
long lastSent = 0, lastErrors = 0;
for (var t = 1; ; t++)
{
    var remainingMs = (start + t * Stopwatch.Frequency - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
    if (WaitHandle.WaitAny(stopHandles, (int)Math.Max(remainingMs, 0)) != WaitHandle.WaitTimeout) break;

    var sent = sender.Sent;
    var errors = sender.Errors;
    Console.WriteLine($"t={t} s: enviados {sent - lastSent}, erros de envio {errors - lastErrors}{(errors > lastErrors ? $" ({sender.LastError})" : "")}, {(state.IsIdle ? "ocioso" : "ativo")}");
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
Console.WriteLine($"CPU do processo inteiro: {cpuSeconds / clockSeconds * 100:F2}% de um núcleo ({cpuSeconds:F3} s de CPU em {clockSeconds:F2} s)");

return failure is null && !endedByError ? 0 : 1;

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

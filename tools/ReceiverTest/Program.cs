using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

// Receptor da Etapa 2. Não faz parte do app.
// Uso: ReceiverTest list
//      ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N]   (Ctrl+C para parar; --segundos para depois de N segundos, útil em roteiro)
// Escuta o UDP, conta pacotes pela sequência e toca o canal 1 na saída escolhida (padrão se omitida).
// --sem-audio só conta pacotes, sem abrir nenhuma saída: use para testar na mesma máquina do emissor (com áudio haveria laço).
// Fila só de prova (D7): sem pré-enchimento nem correção de drift. Volume, mudo e dispositivo padrão do Windows nunca são alterados.

Console.OutputEncoding = System.Text.Encoding.UTF8;

var noAudio = args.Contains("--sem-audio");
var maxSeconds = 0;
var positionalList = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--sem-audio") continue;
    if (args[i] == "--segundos" && i + 1 < args.Length && int.TryParse(args[i + 1], out maxSeconds) && maxSeconds > 0) i++;
    else positionalList.Add(args[i]);
}

var positional = positionalList.ToArray();

if (positional.Length > 0 && positional[0] == "list")
{
    var defaultId = OutputDeviceInfo.Resolve().Id;
    foreach (var device in OutputDeviceInfo.ListActive())
    {
        Console.WriteLine($"{(device.Id == defaultId ? "* " : "  ")}{device.Name}");
        Console.WriteLine($"    identificador: {device.Id}");
        Console.WriteLine($"    formato do mix: {device.MixFormat}");
    }

    Console.WriteLine("(* = saída padrão)");
    return 0;
}

var port = PacketHeader.DefaultPort;
if (positional.Length > 0 && (!int.TryParse(positional[0], out port) || port is < 1 or > 65535) || positional.Length > 2)
{
    Console.WriteLine("uso: ReceiverTest list | ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N]");
    return 2;
}

var deviceId = positional.Length > 1 ? positional[1] : null;

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");

PcmPlayer? player = null;
if (!noAudio)
{
    try
    {
        var info = OutputDeviceInfo.Resolve(deviceId);
        player = PcmPlayer.Create(deviceId);
        Console.WriteLine($"saída ({(deviceId is null ? "padrão" : "pedida")}): {info.Name}");
        Console.WriteLine($"identificador: {info.Id}");
        Console.WriteLine($"formato do mix do dispositivo: {info.MixFormat}");
        Console.WriteLine($"modo compartilhado, event sync, latência pedida {PcmPlayer.RequestedLatencyMilliseconds} ms, efetiva (informada pelo player) {player.LatencyMilliseconds} ms");
        Console.WriteLine($"fila: BufferedWaveProvider de no máximo {PcmPlayer.MaxQueueMilliseconds} ms, sem pré-enchimento, descarta no estouro");
    }
    catch (Exception e)
    {
        Console.WriteLine($"não consegui abrir a saída de áudio: {e.GetType().Name}: {e.Message}");
        return 1;
    }
}
else
{
    Console.WriteLine("--sem-audio: nenhuma saída aberta, só contagem de pacotes");
}

using var _ = player;

UdpAudioReceiver receiver;
try
{
    receiver = new UdpAudioReceiver(port);
}
catch (SocketException e)
{
    Console.WriteLine($"não consegui escutar a porta UDP {port}: {e.SocketErrorCode}: {e.Message}");
    return 1;
}

using var __ = receiver;
var stats = receiver.Stats;
var previous = new Totals();
var stopped = new ManualResetEventSlim();

receiver.SourceChanged += origin =>
{
    if (receiver.SourceChanges > 1)
    {
        previous.Add(stats);
        Console.WriteLine($"emissor reiniciado ou trocado: nova origem {origin}. Contadores zerados (da sessão anterior: recebidos {stats.Received}, perdidos {stats.Lost}, fora de ordem {stats.OutOfOrder}, inválidos {stats.Invalid})");
    }
    else
    {
        Console.WriteLine($"primeira origem: {origin}");
    }
};

if (player is not null)
{
    receiver.PacketReceived += (in PacketHeader header, ReadOnlySpan<byte> payload) =>
    {
        if (header.Channel == PacketChannel.System) player.AddSamples(payload);
    };
    player.Stopped += e =>
    {
        Console.WriteLine(e is null ? "a saída parou" : $"a saída parou com erro: {e.GetType().Name}: {e.Message}");
        stopped.Set();
    };
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

Console.WriteLine($"escutando a porta UDP {receiver.LocalPort}, em todas as interfaces. Ctrl+C para parar.");
var start = Stopwatch.GetTimestamp();
player?.Start();
receiver.Start();

WaitHandle[] stopHandles = [cancel.Token.WaitHandle, stopped.WaitHandle];
var lastReceived = 0L;
for (var t = 1; ; t++)
{
    var remainingMs = (start + t * Stopwatch.Frequency - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
    if (WaitHandle.WaitAny(stopHandles, (int)Math.Max(remainingMs, 0)) != WaitHandle.WaitTimeout) break;

    var received = stats.Received;
    var queue = "fila n/a";
    if (player is not null)
    {
        player.TakeQueueRange(out var min, out var max);
        queue = $"fila {min} a {max} ms, esvaziamentos {player.Underruns}, estouros {player.Overflows}";
    }

    Console.WriteLine($"t={t} s: recebidos {received - lastReceived} (total {received}), perdidos {stats.Lost}, fora de ordem {stats.OutOfOrder}, inválidos {stats.Invalid}, {queue}");
    lastReceived = received;
    if (maxSeconds > 0 && t >= maxSeconds) break;
}

var clockSeconds = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
receiver.Dispose();
previous.Add(stats);

Console.WriteLine("--- resumo ---");
Console.WriteLine($"duração: {clockSeconds:F2} s, origens (contando a primeira): {receiver.SourceChanges}, erros de recepção: {receiver.ReceiveErrors}");
Console.WriteLine($"recebidos {previous.Received}, perdidos {previous.Lost}, fora de ordem {previous.OutOfOrder}, duplicados {previous.Duplicates}, inválidos {previous.Invalid}");
var expected = previous.Received + previous.Lost;
Console.WriteLine($"perda: {(expected == 0 ? 0 : previous.Lost * 100.0 / expected):F3}% ({previous.Lost} de {expected} esperados)");
if (player is not null)
    Console.WriteLine($"esvaziamentos da fila com o emissor ativo: {player.Underruns}, estouros da fila: {player.Overflows}");

return 0;

// Soma das sessões (um emissor reiniciado zera os contadores do receptor).
sealed class Totals
{
    public long Received, Lost, OutOfOrder, Duplicates, Invalid;

    public void Add(PacketReceiveStats stats)
    {
        Received += stats.Received;
        Lost += stats.Lost;
        OutOfOrder += stats.OutOfOrder;
        Duplicates += stats.Duplicates;
        Invalid += stats.Invalid;
    }
}

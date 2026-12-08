using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

// Receptor de teste das Etapas 2 e 3. Não faz parte do app.
// Uso: ReceiverTest list
//      ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N] [--alvo-ms N]   (Ctrl+C para parar)
// Escuta o UDP, registra cada emissor (IP e porta de origem, até 8) num jitter buffer, mistura os canais de sistema e toca na saída escolhida
// (a saída padrão do Windows, seguida se mudar, quando o identificador é omitido).
// --sem-audio não abre nenhuma saída: um puxador simulado lê o mixer a cada 10 ms (480 quadros). Use na mesma máquina do emissor (com áudio haveria laço).
// Etapa 3, parte 3: responde ao ping do emissor com eco (canal de controle), mostra por emissor o RTT que ele informou e, no resumo, ecos enviados, descartados e controle inválido.
// --alvo-ms N muda o atraso alvo de cada jitter buffer (5 a 200, padrão 30). Volume, mudo e dispositivo padrão do Windows nunca são alterados.

Console.OutputEncoding = System.Text.Encoding.UTF8;

var noAudio = args.Contains("--sem-audio");
var maxSeconds = 0;
var targetMs = JitterBuffer.DefaultTargetMs;
var positionalList = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--sem-audio") continue;
    if (args[i] == "--segundos" && i + 1 < args.Length && int.TryParse(args[i + 1], out maxSeconds) && maxSeconds > 0) i++;
    else if (args[i] == "--alvo-ms" && i + 1 < args.Length && int.TryParse(args[i + 1], out targetMs) && targetMs is >= JitterBuffer.MinTargetMs and <= JitterBuffer.MaxTargetMs) i++;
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
    Console.WriteLine($"uso: ReceiverTest list | ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N] [--alvo-ms N (de {JitterBuffer.MinTargetMs} a {JitterBuffer.MaxTargetMs})]");
    return 2;
}

var deviceId = positional.Length > 1 ? positional[1] : null;

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
Console.WriteLine($"alvo de atraso de cada jitter buffer: {targetMs} ms, no máximo {SenderRegistry.MaxSenders} emissores");

var registry = new SenderRegistry(targetMs);
var echoResponder = new ControlEchoResponder();
var mixer = new Mixer(registry);
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

AudioOutput? output = null;
CallbackMeter simulatedMeter = new(Stopwatch.Frequency);
Thread? puller = null;
if (!noAudio)
{
    output = new AudioOutput(mixer.Read, registry.RestartAll, deviceId);
    output.StateChanged += (state, message) => Console.WriteLine($"[saída] {state}: {message}");
    Console.WriteLine($"saída: {(deviceId is null ? "padrão do Windows, seguida se mudar" : $"dispositivo fixo {deviceId}")}; modo compartilhado, event sync, latência pedida {PcmPlayer.RequestedLatencyMilliseconds} ms");
}
else
{
    Console.WriteLine("--sem-audio: nenhuma saída aberta; um puxador simulado lê o mixer a cada 10 ms (480 quadros)");
    puller = new Thread(() =>
    {
        var buffer = new byte[480 * JitterBuffer.BytesPerFrame];
        var begin = Stopwatch.GetTimestamp();
        for (var n = 1; !cancel.IsCancellationRequested; n++)
        {
            var due = begin + n * Stopwatch.Frequency / 100; // relógio absoluto: um atraso não acumula
            while (Stopwatch.GetTimestamp() < due && !cancel.IsCancellationRequested) Thread.Sleep(1);
            var t0 = Stopwatch.GetTimestamp();
            mixer.Read(buffer, t0);
            simulatedMeter.Record(buffer.Length / JitterBuffer.BytesPerFrame, Stopwatch.GetTimestamp() - t0);
        }
    }) { IsBackground = true, Name = "ReceiverTest.SimulatedPuller" };
}

UdpAudioReceiver receiver;
try
{
    receiver = new UdpAudioReceiver(port, echoResponder.Respond);
}
catch (SocketException e)
{
    Console.WriteLine($"não consegui escutar a porta UDP {port}: {e.SocketErrorCode}: {e.Message}");
    output?.Dispose();
    return 1;
}

using var _ = receiver;
using var __ = output;
receiver.PacketReceived += (SenderKey key, in PacketHeader header, ReadOnlySpan<byte> payload, long now) => registry.Push(key, header, payload, now);

Console.WriteLine($"escutando a porta UDP {receiver.LocalPort}, em todas as interfaces. Ctrl+C para parar.");
var start = Stopwatch.GetTimestamp();
output?.Start();
puller?.Start();
receiver.Start();

// Último retrato de cada emissor visto, para o resumo incluir os que já expiraram. Uma chave que volta depois de expirar sobrescreve a anterior.
var history = new Dictionary<SenderKey, SenderSnapshot>();
// Recebidos por emissor no segundo anterior: o delta sai de cada emissor, para um que sai da lista não zerar a soma e dar delta negativo.
var lastReceived = new Dictionary<SenderKey, long>();
var receivedTotal = 0L;
for (var t = 1; ; t++)
{
    var remainingMs = (start + t * Stopwatch.Frequency - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
    if (cancel.Token.WaitHandle.WaitOne((int)Math.Max(remainingMs, 0))) break;

    var statuses = registry.GetSnapshots(Stopwatch.GetTimestamp(), output?.LatencyMilliseconds ?? 0);
    foreach (var s in statuses) history[s.Key] = s.Snapshot;
    var receivedNow = 0L;
    foreach (var s in statuses)
    {
        // Chave que volta depois de expirar recomeça do zero: conta só o que veio de novo.
        var before = lastReceived.GetValueOrDefault(s.Key);
        receivedNow += s.Snapshot.Received >= before ? s.Snapshot.Received - before : s.Snapshot.Received;
        lastReceived[s.Key] = s.Snapshot.Received;
    }
    receivedTotal += receivedNow;
    Console.WriteLine($"t={t} s: emissores {statuses.Length}, recebidos {receivedNow} (total {receivedTotal}), inválidos {receiver.InvalidPackets}, rejeitados {registry.Rejected}, microfone {registry.IgnoredChannel}, ecos {receiver.EchosSent}, ganho do limitador {mixer.Gain:F3}");
    foreach (var s in statuses)
    {
        var p = s.Snapshot;
        Console.WriteLine($"    {Format(s.Key)} {p.State}: recebidos {p.Received}, perdidos {p.Lost}, fora de ordem {p.OutOfOrder}, atrasados {p.LateDiscarded}, esvaziamentos {p.Underruns}, transbordamentos {p.Overflows}, deriva -{p.DriftDrops}/+{p.DriftRepeats}, perda em janela {p.LossPercent:F2}%, atraso do buffer {p.BufferDelayMs:F1} ms, RTT informado {(p.RttMs is { } r ? $"{r:F2} ms (metade {r / 2:F2} ms)" : "não medido")}, latência estimada {p.EstimatedLatencyMs:F1} ms");
    }

    if (maxSeconds > 0 && t >= maxSeconds) break;
}

var clockSeconds = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
cancel.Cancel();
puller?.Join(1000);
receiver.Dispose();
foreach (var s in registry.GetSnapshots(Stopwatch.GetTimestamp(), 0)) history[s.Key] = s.Snapshot;

Console.WriteLine("--- resumo ---");
Console.WriteLine($"duração: {clockSeconds:F2} s, emissores criados {registry.Created}, expirados {registry.Expired}, rejeitados (9º em diante) {registry.Rejected}, microfone ignorado {registry.IgnoredChannel}, inválidos {receiver.InvalidPackets}, erros de recepção {receiver.ReceiveErrors}, quadros limitados {mixer.LimitedFrames}");
Console.WriteLine($"controle: ecos enviados {receiver.EchosSent}, ecos descartados pelo limite {echoResponder.Throttled}, controle inválido {echoResponder.Invalid}, erros de envio do eco {receiver.EchoErrors}; pings de emissor registrado {registry.ControlPings}, de desconhecido {registry.ControlUnknownSender}");
foreach (var (key, p) in history)
{
    var expected = p.Received + p.Lost;
    Console.WriteLine($"    {Format(key)}: recebidos {p.Received}, perdidos {p.Lost} ({(expected == 0 ? 0 : p.Lost * 100.0 / expected):F3}%), fora de ordem {p.OutOfOrder}, duplicados {p.Duplicates}, atrasados {p.LateDiscarded}, esvaziamentos {p.Underruns}, transbordamentos {p.Overflows}, ressincronizações {p.Resyncs}, deriva -{p.DriftDrops}/+{p.DriftRepeats}, estado final {p.State}");
}

var meter = output is not null ? output.Meter.Snapshot() : simulatedMeter.Snapshot();
Console.WriteLine($"callback ({(output is not null ? "WASAPI" : "puxador simulado")}): {meter.Reads} leituras, quadros pedidos de {meter.MinFrames} a {meter.MaxFrames}, duração: <50 us {meter.Under50Us}, <200 us {meter.Under200Us}, <1 ms {meter.Under1Ms}, <5 ms {meter.Under5Ms}, >=5 ms {meter.AtLeast5Ms}, máxima {meter.MaxMicroseconds} us (inclui a espera pelo lock dos buffers)");
if (output is not null) Console.WriteLine($"saída: {output.State}, aberturas {output.Opens}");

return 0;

static string Format(SenderKey key)
{
    var bytes = BitConverter.GetBytes(key.Address);
    return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.{bytes[3]}:{key.Port}";
}

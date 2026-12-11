using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using EarMerge.Network;

// Receptor de teste das Etapas 2 e 3. Não faz parte do app.
// Uso: ReceiverTest list
//      ReceiverTest mics
//      ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N] [--alvo-ms N] [--mic-tom HZ] [--mic-todos] [--mic [id]]   (Ctrl+C para parar)
// Escuta o UDP, registra cada emissor (IP e porta de origem, até 8) num jitter buffer, mistura os canais de sistema e toca na saída escolhida
// (a saída padrão do Windows, seguida se mudar, quando o identificador é omitido).
// --sem-audio não abre nenhuma saída: um puxador simulado lê o mixer a cada 10 ms (480 quadros). Use na mesma máquina do emissor (com áudio haveria laço).
// Etapa 3, parte 3: responde ao ping do emissor com eco (canal de controle), mostra por emissor o RTT que ele informou e, no resumo, ecos enviados, descartados e controle inválido.
// --alvo-ms N muda o atraso alvo de cada jitter buffer (5 a 200, padrão 30). Volume, mudo e dispositivo padrão do Windows nunca são alterados.
// Etapa 4, parte 1 (microfone de retorno, sem microfone real): --mic-tom HZ usa um tom sintético no lugar do microfone, em blocos de 5 ms, gerado só enquanto
// alguma chave está ligada. As teclas 1 a 8 ligam e desligam a chave do emissor de mesmo número na lista, e M liga e desliga o mudo. --mic-todos (pede --mic-tom)
// liga a chave de todo emissor que aparecer, para o smoke sem teclado. A chave nasce desligada: sem tecla nem --mic-todos nenhum pacote de canal 2 sai.
// Etapa 4, parte 2 (microfone real): `mics` lista os microfones ativos (identificador, formato do mix, * = entrada padrão do sistema). --mic [id] captura o microfone
// de verdade (o do sistema, seguido se mudar, sem id), exclusivo com --mic-tom e --mic-todos. O microfone só é aberto enquanto alguma chave (teclas 1 a 8) estiver ligada
// e fecha quando a última desliga; M liga o mudo. O id, se houver, é o argumento seguinte que não começa com "--": ponha a porta e a saída antes de --mic.
// O formato (48000 Hz, 2 canais, float) é pedido ao Windows, que converte; não há reamostrador nem downmix aqui. Volume, mudo e dispositivo padrão nunca são alterados.

Console.OutputEncoding = System.Text.Encoding.UTF8;

var noAudio = args.Contains("--sem-audio");
var maxSeconds = 0;
var targetMs = JitterBuffer.DefaultTargetMs;
var micTone = 0.0;
var micAll = args.Contains("--mic-todos");
var micReal = false;
string? micDevice = null;
var positionalList = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--sem-audio" || args[i] == "--mic-todos") continue;
    if (args[i] == "--mic")
    {
        micReal = true;
        if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) micDevice = args[++i];
        continue;
    }

    if (args[i] == "--mic-tom" && i + 1 < args.Length && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out micTone) && micTone is >= 20 and <= 20000)
    {
        i++;
        continue;
    }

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

if (positional.Length > 0 && positional[0] == "mics")
{
    var defaultMic = MicrophoneDeviceInfo.DefaultId();
    var mics = MicrophoneDeviceInfo.ListActive();
    foreach (var mic in mics)
    {
        Console.WriteLine($"{(mic.Id == defaultMic ? "* " : "  ")}{mic.Name}");
        Console.WriteLine($"    identificador: {mic.Id}");
        Console.WriteLine($"    formato do mix: {mic.MixFormat}");
    }

    Console.WriteLine(mics.Count == 0 ? "(nenhum microfone ativo)" : "(* = entrada padrão do sistema)");
    return 0;
}

var port = PacketHeader.DefaultPort;
if (positional.Length > 0 && (!int.TryParse(positional[0], out port) || port is < 1 or > 65535) || positional.Length > 2 || micAll && micTone == 0 || micReal && micTone > 0)
{
    Console.WriteLine($"uso: ReceiverTest list | ReceiverTest mics | ReceiverTest [porta] [identificador da saída] [--sem-audio] [--segundos N] [--alvo-ms N (de {JitterBuffer.MinTargetMs} a {JitterBuffer.MaxTargetMs})] [--mic-tom HZ (de 20 a 20000)] [--mic-todos (pede --mic-tom)] [--mic [id] (exclusivo com --mic-tom)]");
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
var micReturn = new MicrophoneReturn(registry, receiver.SendTo);
MicrophoneController? micController = null;
if (micReal)
{
    micController = new MicrophoneController(registry, micReturn, micDevice);
    micController.Log += message => Console.WriteLine($"[microfone] {message}");
    Console.WriteLine($"microfone real: {(micDevice is null ? "entrada padrão do sistema, seguida se mudar" : $"dispositivo fixo {micDevice}")}; aberto só com alguma chave ligada (teclas 1 a 8), M liga o mudo");
}

Thread? micThread = null;
if (micTone > 0)
{
    Console.WriteLine($"microfone sintético: tom de {micTone} Hz em blocos de 5 ms, gerado só com alguma chave ligada{(micAll ? "; --mic-todos liga a chave de todo emissor" : "; teclas 1 a 8 ligam e desligam a chave, M o mudo")}");
    micThread = new Thread(() =>
    {
        var samples = new float[PcmBlockFragmenter.SamplesPerBlock];
        var begin = Stopwatch.GetTimestamp();
        long frame = 0;
        for (var n = 1; !cancel.IsCancellationRequested; n++)
        {
            var due = begin + n * Stopwatch.Frequency / 200; // relógio absoluto de blocos de 5 ms: um atraso não acumula
            while (Stopwatch.GetTimestamp() < due && !cancel.IsCancellationRequested) Thread.Sleep(1);
            if (micAll)
                foreach (var entry in registry.Entries)
                    if (!entry.Microphone.Enabled) registry.SetMicrophone(entry.Key, true);
            if (!registry.AnyMicrophoneEnabled) continue; // D4: sem chave ligada o microfone nem é capturado (aqui, gerado)
            for (var j = 0; j < PcmBlockFragmenter.FramesPerBlock; j++, frame++)
            {
                var v = (float)(0.3 * Math.Sin(2 * Math.PI * micTone * frame / PcmBlockFragmenter.SampleRate));
                samples[j * 2] = v;
                samples[j * 2 + 1] = v;
            }

            micReturn.Write(samples);
        }
    }) { IsBackground = true, Name = "ReceiverTest.MicTone" };
}

Thread? keyThread = null;
if (!Console.IsInputRedirected)
{
    keyThread = new Thread(() =>
    {
        try
        {
            while (!cancel.IsCancellationRequested)
            {
                if (!Console.KeyAvailable)
                {
                    Thread.Sleep(50);
                    continue;
                }

                var key = Console.ReadKey(true).KeyChar;
                if (key is >= '1' and <= '8')
                {
                    var entries = registry.Entries;
                    var index = key - '1';
                    if (index >= entries.Length)
                    {
                        Console.WriteLine($"[tecla {key}] não há emissor {index + 1} na lista");
                        continue;
                    }

                    var on = !entries[index].Microphone.Enabled;
                    registry.SetMicrophone(entries[index].Key, on);
                    Console.WriteLine($"[tecla {key}] microfone para {Format(entries[index].Key)}: {(on ? "LIGADO" : "desligado")}");
                }
                else if (key is 'm' or 'M')
                {
                    micReturn.Muted = !micReturn.Muted;
                    Console.WriteLine($"[M] mudo do microfone: {(micReturn.Muted ? "LIGADO" : "desligado")}");
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or IOException)
        {
            // sem console interativo (a entrada foi redirecionada ou não existe): o laço de teclas só termina, o resto do teste segue
        }
    }) { IsBackground = true, Name = "ReceiverTest.Keys" };
}

Console.WriteLine($"escutando a porta UDP {receiver.LocalPort}, em todas as interfaces. Ctrl+C para parar.");
var start = Stopwatch.GetTimestamp();
output?.Start();
puller?.Start();
receiver.Start();
micController?.Start();
micThread?.Start();
keyThread?.Start();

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
    var micTargets = registry.Entries.Where(e => e.Microphone.Enabled).Select(e => $"{Format(e.Key)} ({e.Microphone.Sent} pacotes)").ToArray();
    var capture = micController is null ? "" : $", captura {(micController.DeviceName is { } micName ? $"aberta ({micName}, latência informada pelo NAudio {micController.LatencyMilliseconds} ms)" : "fechada")}";
    Console.WriteLine($"    microfone: {(micReturn.Muted ? "MUDO" : micReturn.IsSending ? "ENVIANDO" : "parado")}{capture}, nível pico {micReturn.Level.Peak:F2}, chave ligada para: {(micTargets.Length == 0 ? "ninguém" : string.Join(", ", micTargets))}");
    for (var k = 0; k < statuses.Length; k++)
    {
        var s = statuses[k];
        var p = s.Snapshot;
        Console.WriteLine($"    [{k + 1}] {Format(s.Key)}{(statuses[k].Name is { } senderName ? $" \"{senderName}\"" : "")}{(registry.IsMicrophoneEnabled(s.Key) ? " (microfone ligado)" : "")} {p.State}: recebidos {p.Received}, perdidos {p.Lost}, fora de ordem {p.OutOfOrder}, atrasados {p.LateDiscarded}, esvaziamentos {p.Underruns}, transbordamentos {p.Overflows}, deriva -{p.DriftDrops}/+{p.DriftRepeats}, perda em janela {p.LossPercent:F2}%, atraso do buffer {p.BufferDelayMs:F1} ms, RTT informado {(p.RttMs is { } r ? $"{r:F2} ms (metade {r / 2:F2} ms)" : "não medido")}, latência estimada {p.EstimatedLatencyMs:F1} ms");
    }

    if (maxSeconds > 0 && t >= maxSeconds) break;
}

var clockSeconds = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
cancel.Cancel();
puller?.Join(1000);
micThread?.Join(1000);
micController?.Dispose(); // fecha o microfone antes do soquete: a captura não pode escrever num receptor já fechado
receiver.Dispose();
foreach (var s in registry.GetSnapshots(Stopwatch.GetTimestamp(), 0)) history[s.Key] = s.Snapshot;

Console.WriteLine("--- resumo ---");
Console.WriteLine($"duração: {clockSeconds:F2} s, emissores criados {registry.Created}, expirados {registry.Expired}, rejeitados (9º em diante) {registry.Rejected}, microfone ignorado {registry.IgnoredChannel}, inválidos {receiver.InvalidPackets}, erros de recepção {receiver.ReceiveErrors}, quadros limitados {mixer.LimitedFrames}");
Console.WriteLine($"controle: ecos enviados {receiver.EchosSent}, ecos descartados pelo limite {echoResponder.Throttled}, controle inválido {echoResponder.Invalid}, erros de envio do eco {receiver.EchoErrors}; pings de emissor registrado {registry.ControlPings}, de desconhecido {registry.ControlUnknownSender}");
Console.WriteLine($"microfone de retorno (canal 2): pacotes enviados {receiver.DatagramsSent}, erros de envio {receiver.SendErrors}, mudo {(micReturn.Muted ? "ligado" : "desligado")}; por emissor ainda na lista: {(registry.Entries.Length == 0 ? "nenhum" : string.Join(", ", registry.Entries.Select(e => $"{Format(e.Key)} enviou {e.Microphone.Sent}")))}");
if (micController is not null) Console.WriteLine($"microfone real: aberturas {micController.Opens}, falhas seguidas no fim {micController.Failures}, captura {(micController.IsOpen ? "ainda aberta" : "fechada")}");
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

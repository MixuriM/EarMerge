using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using EarMerge.Core;
using EarMerge.Network;

// Emissor simulado da Etapa 3. Não faz parte do app: não captura nada, só gera um tom e o envia como se fosse um emissor,
// com defeitos de rede programáveis. Cada processo usa a porta local que o sistema der, então várias instâncias no mesmo PC são
// emissores distintos (D2: o receptor identifica o emissor por IP e porta de origem).
// Uso: FakeSender <ip> [porta] [--tom HZ] [--segundos N] [--ppm N] [--perda PERCENT] [--atraso-ms N] [--jitter-ms N]
//                 [--reordenar PERCENT] [--rajada MS] [--seq-inicial N] [--semente N] [--sem-controle] [--so-controle-apos N] [--so-controle]
// Por padrão manda 1 ping por segundo pelo mesmo soquete do áudio (canal de controle, Etapa 3 parte 3) e mede o RTT; --sem-controle desliga.
// --so-controle-apos N para o áudio depois de N s e segue só pingando até --segundos (obrigatório, maior que N): simula o PC do emissor em silêncio com o app vivo.
// --so-controle não manda áudio desde o início e só pinga até --segundos (obrigatório): o emissor em silêncio que o receptor só conhece pelo ping (Etapa 4, D1).
// Etapa 4: o emissor também recebe o canal 2 (microfone de retorno) do receptor e, no resumo, conta os pacotes recebidos, perdidos, truncados e os descartados.
// Etapa 6, parte 2a: --nome TEXTO manda esse nome do emissor no canal de controle (padrão: sem nome, o receptor mostra IP e porta); o SenderTest real manda Environment.MachineName.
// Sem --segundos roda até Ctrl+C. Para testar na mesma máquina use o ReceiverTest com --sem-audio (nunca com áudio: forma laço).

Console.OutputEncoding = System.Text.Encoding.UTF8;

const string Usage = "uso: FakeSender <ip> [porta] [--tom HZ] [--segundos N] [--ppm N] [--perda PERCENT] [--atraso-ms N] [--jitter-ms N] [--reordenar PERCENT] [--rajada MS] [--seq-inicial N] [--semente N] [--sem-controle] [--so-controle-apos N] [--so-controle] [--nome TEXTO]";

if (!Options.TryParse(args, out var options, out var error))
{
    Console.WriteLine(error);
    Console.WriteLine(Usage);
    return 2;
}

var seed = options.Seed ?? Environment.TickCount;
var rng = new Random(seed);
Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
Console.WriteLine($"destino {options.Address}:{options.Port}, tom {options.ToneHz} Hz, {(options.Seconds > 0 ? options.Seconds + " s" : "até Ctrl+C")}, ppm {options.Ppm}, perda {options.LossPercent}%, atraso {options.DelayMs} ms, jitter {options.JitterMs} ms, reordenar {options.ReorderPercent}%, rajada {options.BurstMs} ms, sequência inicial {options.FirstSequence}, semente {seed}, controle {(options.NoControl ? "desligado" : "ligado")}{(options.ControlOnlyAfter > 0 ? $", só controle depois de {options.ControlOnlyAfter} s" : "")}{(options.ControlOnly ? ", só controle desde o início" : "")}{(options.Name is null ? "" : $", nome \"{options.Name}\"")}");

using var sender = new UdpAudioSender(options.Address, options.Port);
var rtt = new RttTracker(Stopwatch.Frequency);
using var pinger = new ControlPinger(sender, rtt, name: options.Name);
if (!options.NoControl) pinger.Start();
sender.StartReceive(); // idempotente: o pinger já inicia; sem controle ainda é preciso receber o canal 2
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

// O relógio padrão do Windows tem passo de 15,6 ms: sem isto o Sleep(1) estoura a espera e o ppm medido seria do agendador.
var highResolutionTimer = OperatingSystem.IsWindows() && Native.TimeBeginPeriod(1) == 0;

const int FramesPerBlock = PcmBlockFragmenter.FramesPerBlock;
var ticksPerBlock = Stopwatch.Frequency * FramesPerBlock / (double)PcmBlockFragmenter.SampleRate / (1 + options.Ppm * 1e-6);
var totalBlocks = options.Seconds > 0 ? (long)(options.Seconds * PcmBlockFragmenter.SampleRate / FramesPerBlock) : long.MaxValue;

var builder = new PacketBuilder(PacketChannel.System, options.FirstSequence);
var payload = new byte[PcmBlockFragmenter.BlockBytes];
var packet = new byte[PacketBuilder.MaxPacketBytes];
var releases = new PriorityQueue<byte[], (long Time, long Order)>();
byte[]? held = null; // pacote segurado para sair depois do próximo (--reordenar)
long order = 0, generated = 0, simulatedLosses = 0, reordered = 0, maxLateTicks = 0, lastBlockClock = 0;

var start = Stopwatch.GetTimestamp();
var audioBlocks = options.ControlOnly ? 0 : options.ControlOnlyAfter > 0 ? Math.Min(totalBlocks, (long)options.ControlOnlyAfter * PcmBlockFragmenter.SampleRate / FramesPerBlock) : totalBlocks;
var endTime = options.ControlOnly || options.ControlOnlyAfter > 0 ? start + options.Seconds * Stopwatch.Frequency : 0; // com só controle, o laço espera até o fim em vez de sair quando o áudio acaba
var burstTicks = (long)(options.BurstMs * Stopwatch.Frequency / 1000);
var delayTicks = (long)(options.DelayMs * Stopwatch.Frequency / 1000);
var jitterTicks = (long)(options.JitterMs * Stopwatch.Frequency / 1000);

while (!cancel.IsCancellationRequested)
{
    var now = Stopwatch.GetTimestamp();
    while (releases.TryPeek(out var due, out var key) && key.Time <= now)
    {
        releases.Dequeue();
        sender.Send(due);
    }

    var blockTime = start + (long)(generated * ticksPerBlock); // instante absoluto: nunca soma esperas
    if (generated < audioBlocks && blockTime <= now)
    {
        maxLateTicks = Math.Max(maxLateTicks, now - blockTime);
        lastBlockClock = now;
        FillTone(payload, generated * FramesPerBlock, options.ToneHz);
        var length = builder.Build(payload, packet); // a sequência avança mesmo se o pacote for descartado de propósito
        generated++;

        if (options.LossPercent > 0 && rng.NextDouble() * 100 < options.LossPercent)
        {
            simulatedLosses++;
            continue;
        }

        var copy = packet.AsSpan(0, length).ToArray();
        var release = blockTime;
        if (burstTicks > 0) release = start + (release - start + burstTicks - 1) / burstTicks * burstTicks;
        release += delayTicks + (jitterTicks > 0 ? (long)(rng.NextDouble() * jitterTicks) : 0);

        if (held is null && options.ReorderPercent > 0 && rng.NextDouble() * 100 < options.ReorderPercent)
        {
            held = copy;
            continue;
        }

        releases.Enqueue(copy, (release, order++));
        if (held is not null)
        {
            releases.Enqueue(held, (release, order++)); // sai logo depois do vizinho seguinte: ordem trocada
            held = null;
            reordered++;
        }

        continue;
    }

    if (generated >= audioBlocks && releases.Count == 0 && held is null && now >= endTime) break;

    if (generated >= audioBlocks && held is not null)
    {
        releases.Enqueue(held, (now, order++));
        held = null;
        continue;
    }

    var next = generated < audioBlocks ? blockTime : endTime > 0 ? endTime : long.MaxValue;
    if (releases.TryPeek(out _, out var head)) next = Math.Min(next, head.Time);
    WaitUntil(next);
}

var clockSeconds = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
if (highResolutionTimer) Native.TimeEndPeriod(1);

Console.WriteLine("--- resumo ---");
var blockSeconds = (lastBlockClock - start) / (double)Stopwatch.Frequency;
Console.WriteLine($"duração: {clockSeconds:F2} s, blocos de 5 ms gerados: {generated}, ritmo medido {(generated > 1 ? $"{(generated - 1) / blockSeconds:F3}" : "sem áudio")} por segundo (nominal {200 * (1 + options.Ppm * 1e-6):F3}), maior atraso do agendador {maxLateTicks * 1000.0 / Stopwatch.Frequency:F2} ms");
Console.WriteLine($"enviados: {sender.Sent}, perdidos simulados: {simulatedLosses}, trocados de ordem: {reordered}, erros de envio: {sender.Errors}, LastError: {sender.LastError}");
Console.WriteLine(options.NoControl
    ? "controle: desligado (--sem-controle)"
    : $"controle: pings enviados {rtt.PingsSent}, ecos recebidos {rtt.EchoesReceived}, descartados {rtt.Discarded}, inválidos {pinger.InvalidEchoes}, descartados na recepção {sender.DiscardedReceived}; RTT último {FormatMs(rtt.LastRttMs)}, média {FormatMs(rtt.AverageRttMs)}");
Console.WriteLine($"microfone (canal 2): pacotes recebidos {sender.MicrophoneReceivedCount}, perdidos pela sequência {sender.Microphone.Lost}, fora de ordem {sender.Microphone.OutOfOrder}, duplicados {sender.Microphone.Duplicates}, payload truncado {sender.Microphone.TruncatedPayloads}, datagramas descartados na recepção (inválidos ou de outra origem) {sender.DiscardedReceived}");
return sender.Errors == 0 ? 0 : 1;

static string FormatMs(double? ms) => ms is null ? "não medido" : $"{ms.Value:F2} ms";

// Espera híbrida: dorme até cerca de 2 ms antes e gira no resto.
static void WaitUntil(long target)
{
    while (true)
    {
        var remainingMs = (target - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
        if (remainingMs <= 0) return;
        if (remainingMs > 2) Thread.Sleep((int)(remainingMs - 2));
        else Thread.SpinWait(50);
    }
}

// Tom senoidal estéreo (mesmo sinal nos dois canais), com fase contínua entre blocos.
static void FillTone(Span<byte> destination, long firstFrame, double hz)
{
    for (var j = 0; j < FramesPerBlock; j++)
    {
        var sample = (short)(0.3 * short.MaxValue * Math.Sin(2 * Math.PI * hz * (firstFrame + j) / PcmBlockFragmenter.SampleRate));
        BinaryPrimitives.WriteInt16LittleEndian(destination[(j * 4)..], sample);
        BinaryPrimitives.WriteInt16LittleEndian(destination[(j * 4 + 2)..], sample);
    }
}

static class Native
{
    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    public static extern uint TimeBeginPeriod(uint milliseconds);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    public static extern uint TimeEndPeriod(uint milliseconds);
}

sealed record Options(IPAddress Address, int Port, double ToneHz, int Seconds, double Ppm, double LossPercent, double DelayMs, double JitterMs, double ReorderPercent, double BurstMs, uint FirstSequence, int? Seed, bool NoControl, int ControlOnlyAfter, bool ControlOnly, string? Name = null)
{
    public static bool TryParse(string[] args, out Options options, out string error)
    {
        options = null!;
        error = "";
        var positional = new List<string>();
        double tone = 440, ppm = 0, loss = 0, delay = 0, jitter = 0, reorder = 0, burst = 0;
        int seconds = 0, controlOnlyAfter = 0;
        bool noControl = false, controlOnly = false;
        uint firstSequence = 0;
        int? seed = null;
        string? name = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(args[i]);
                continue;
            }

            if (args[i] == "--so-controle")
            {
                controlOnly = true;
                continue;
            }

            if (args[i] == "--sem-controle")
            {
                noControl = true;
                continue;
            }

            if (i + 1 >= args.Length)
            {
                error = $"falta o valor de {args[i]}";
                return false;
            }

            var value = args[++i];
            var ok = args[i - 1] switch
            {
                "--tom" => Number(value, out tone) && tone is >= 20 and <= 20000,
                "--segundos" => int.TryParse(value, CultureInfo.InvariantCulture, out seconds) && seconds > 0,
                "--ppm" => Number(value, out ppm) && Math.Abs(ppm) <= 100_000,
                "--perda" => Number(value, out loss) && loss is >= 0 and <= 100,
                "--atraso-ms" => Number(value, out delay) && delay >= 0,
                "--jitter-ms" => Number(value, out jitter) && jitter >= 0,
                "--reordenar" => Number(value, out reorder) && reorder is >= 0 and <= 100,
                "--rajada" => Number(value, out burst) && burst >= 0,
                "--seq-inicial" => uint.TryParse(value, CultureInfo.InvariantCulture, out firstSequence),
                "--so-controle-apos" => int.TryParse(value, CultureInfo.InvariantCulture, out controlOnlyAfter) && controlOnlyAfter > 0,
                "--nome" => (name = value).Length > 0,
                "--semente" => int.TryParse(value, CultureInfo.InvariantCulture, out var s) && (seed = s) is not null,
                _ => false,
            };
            if (!ok)
            {
                error = $"valor ou opção inválida: {args[i - 1]} {value}";
                return false;
            }
        }

        if (positional.Count is < 1 or > 2 || !IPAddress.TryParse(positional[0], out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            error = "informe o IP (IPv4) do receptor";
            return false;
        }

        var port = PacketHeader.DefaultPort;
        if (positional.Count == 2 && (!int.TryParse(positional[1], CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535))
        {
            error = "porta inválida";
            return false;
        }

        if (controlOnly && (noControl || seconds <= 0 || controlOnlyAfter > 0))
        {
            error = "--so-controle pede --segundos e não combina com --sem-controle nem com --so-controle-apos";
            return false;
        }

        if (controlOnlyAfter > 0 && (noControl || seconds <= controlOnlyAfter))
        {
            error = "--so-controle-apos N pede --segundos maior que N e não combina com --sem-controle";
            return false;
        }

        options = new Options(address, port, tone, seconds, ppm, loss, delay, jitter, reorder, burst, firstSequence, seed, noControl, controlOnlyAfter, controlOnly, name);
        return true;
    }

    private static bool Number(string text, out double value) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
}

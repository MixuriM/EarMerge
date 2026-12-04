using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

// Diagnóstico descartável da Etapa 1. Não faz parte do app.
// Uso: StartupGapTest [repetições]   (padrão 5)
// Pergunta: os primeiros eventos zerados da captura por processo escondem som que estava tocando?
// Um gravador de loopback do sistema (referência) roda o tempo todo. A captura por processo abre e fecha a cada repetição.
// As duas capturas entregam o QPC de cada pacote (100 ns, mesmo relógio): para a janela em que a captura por processo
// entregou zeros, o programa imprime o pico que a referência viu na mesma janela. Toque música alta e contínua antes de rodar.
// Não grava áudio nem altera mudo, volume ou dispositivo. Limite: a referência é o loopback do sistema, que só vale
// com o dispositivo sem mudo e com volume acima de 0 (nos alto-falantes Realtek do notebook, zera com mudo).

Console.OutputEncoding = System.Text.Encoding.UTF8;
var repetitions = args.Length > 0 && int.TryParse(args[0], out var r) && r > 0 ? r : 5;

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version}");
Console.WriteLine($"relógio: {Stopwatch.Frequency} ticks por segundo (o QPC dos pacotes vem em unidades de 100 ns)");

using var reference = await new WasapiRecorderBuilder().WithLoopbackCapture().BuildAsync();
var referenceLog = new PacketLog();
var referenceChannels = reference.WaveFormat.Channels;
referenceLog.Rate = reference.WaveFormat.SampleRate;
reference.DataAvailable += (buffer, flags, devicePosition, qpc) => referenceLog.Add(buffer, qpc, referenceChannels);
Console.WriteLine($"referência: loopback do sistema em {reference.WaveFormat.SampleRate} Hz, {referenceChannels} canais, {reference.WaveFormat.BitsPerSample} bits");
reference.StartRecording();
Thread.Sleep(1500);

var processFormat = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
for (var rep = 1; rep <= repetitions; rep++)
{
    using var recorder = await new WasapiRecorderBuilder()
        .WithProcessLoopback((uint)Environment.ProcessId, ProcessLoopbackMode.ExcludeTargetProcessTree)
        .WithFormat(processFormat)
        .BuildAsync();
    var log = new PacketLog();
    recorder.DataAvailable += (buffer, flags, devicePosition, qpc) => log.Add(buffer, qpc, 2);
    var startQpc = ToQpc(Stopwatch.GetTimestamp());
    recorder.StartRecording();
    Thread.Sleep(1000);
    recorder.StopRecording();
    Thread.Sleep(300);
    Report(rep, log, referenceLog, startQpc);
    Thread.Sleep(500);
}

reference.StopRecording();
Thread.Sleep(300);
Console.WriteLine($"pico máximo da referência em toda a execução: {Dbfs(referenceLog.MaxPeak())} dBFS (se for -inf, a referência não ouviu nada e o teste não vale)");
return 0;

static long ToQpc(long stopwatchTicks) => (long)(stopwatchTicks * 10_000_000.0 / Stopwatch.Frequency);
static double Ms(long units100ns) => units100ns / 10_000.0;
static string Dbfs(float linear) => linear <= 0f ? "-inf" : (20 * MathF.Log10(linear)).ToString("F1");

static void Report(int rep, PacketLog log, PacketLog reference, long startQpc)
{
    var count = log.Count;
    var first = Array.FindIndex(log.Peak, 0, count, p => p > 0f);
    Console.WriteLine($"--- repetição {rep}: {count} pacotes, {(first < 0 ? "todos zerados" : $"{first} pacotes zerados antes do primeiro com som")}");
    for (var i = 0; i < Math.Min(count, Math.Max(first, 0) + 2); i++)
        Console.WriteLine($"  captura por processo, pacote {i}: início {Ms(log.Qpc[i] - startQpc):F2} ms depois do Start, {log.Frames[i]} quadros ({log.Frames[i] / 48.0:F2} ms), pico {Dbfs(log.Peak[i])} dBFS");
    if (count == 0 || first <= 0)
    {
        Console.WriteLine(first == 0 ? "  o primeiro pacote já tinha som: sem janela de zeros" : "  sem pacotes");
        return;
    }

    var windowStart = log.Qpc[0];
    var windowEnd = log.Qpc[first];
    Console.WriteLine($"  janela de zeros: de {Ms(windowStart - startQpc):F2} ms a {Ms(windowEnd - startQpc):F2} ms depois do Start ({Ms(windowEnd - windowStart):F2} ms)");
    float windowPeak = 0f;
    for (var i = 0; i < reference.Count; i++)
    {
        var begin = reference.Qpc[i];
        var end = begin + (long)(reference.Frames[i] * 10_000_000.0 / reference.Rate);
        if (end <= windowStart || begin >= windowEnd) continue;
        windowPeak = Math.Max(windowPeak, reference.Peak[i]);
        Console.WriteLine($"  referência, pacote que cobre a janela: de {Ms(begin - startQpc):F2} ms a {Ms(end - startQpc):F2} ms, pico {Dbfs(reference.Peak[i])} dBFS");
    }

    Console.WriteLine(windowPeak > 0.001f
        ? $"  RESULTADO: a referência tinha som na janela (pico {Dbfs(windowPeak)} dBFS) e a captura por processo entregou zeros: som perdido ou zerado"
        : "  RESULTADO: a referência também estava em silêncio (abaixo de -60 dBFS) na janela, ou nenhum pacote dela cobriu a janela");
}

sealed class PacketLog
{
    private const int Capacity = 20000;
    public readonly long[] Qpc = new long[Capacity];
    public readonly int[] Frames = new int[Capacity];
    public readonly float[] Peak = new float[Capacity];
    public int Rate = 48000;
    private int _count;
    public int Count => Volatile.Read(ref _count);

    public void Add(ReadOnlySpan<byte> buffer, long qpc, int channels)
    {
        var n = _count;
        if (n >= Capacity) return;
        var samples = MemoryMarshal.Cast<byte, float>(buffer);
        float peak = 0f;
        foreach (var s in samples) peak = Math.Max(peak, Math.Abs(s));
        Qpc[n] = qpc;
        Frames[n] = samples.Length / channels;
        Peak[n] = peak;
        Volatile.Write(ref _count, n + 1);
    }

    public float MaxPeak()
    {
        float m = 0f;
        for (var i = 0; i < Count; i++) m = Math.Max(m, Peak[i]);
        return m;
    }
}

using System.Diagnostics;
using System.Runtime.InteropServices;
using EarMerge.Audio;
using EarMerge.Core;
using NAudio.Wave;

// Diagnóstico da Etapa 1. Não faz parte do app.
// Uso: CaptureTest <segundos> [caminho.wav | -] [identificador do dispositivo de saída]
// Captura o áudio do sistema por processo (formato fixo D1), mede ritmo, silêncio e CPU, e grava um WAV opcional (até 120 s).
// Grave o WAV fora do repositório (ex.: %TEMP%\EarMerge). Mudo, volume e dispositivo padrão do Windows nunca são alterados.
// O identificador do dispositivo só serve para registro: a captura por processo não depende dele.

Console.OutputEncoding = System.Text.Encoding.UTF8;

const int MaxWavSeconds = 120;
const int BytesPerSecondPcm16 = PcmBlockFragmenter.SampleRate * PcmBlockFragmenter.Channels * sizeof(short);

if (args.Length < 1 || !int.TryParse(args[0], out var seconds) || seconds <= 0)
{
    Console.WriteLine("uso: CaptureTest <segundos> [caminho.wav | -] [identificador do dispositivo de saída]");
    return 2;
}

var wavPath = args.Length > 1 && args[1] != "-" ? Path.GetFullPath(args[1]) : null;
var deviceId = args.Length > 2 ? args[2] : null;
if (wavPath is not null && seconds > MaxWavSeconds)
{
    Console.WriteLine($"com WAV o limite é {MaxWavSeconds} s (a gravação fica na memória até o fim).");
    return 2;
}

OutputDeviceInfo device;
try
{
    device = OutputDeviceInfo.Resolve(deviceId);
}
catch (Exception e)
{
    Console.WriteLine($"não consegui identificar o dispositivo de saída: {e.GetType().Name}: {e.Message}");
    return 2;
}

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
Console.WriteLine($"dispositivo de saída ({(deviceId is null ? "padrão" : "pedido")}, só registro): {device.Name}");
Console.WriteLine($"identificador: {device.Id}");
Console.WriteLine($"formato do mix do dispositivo: {device.MixFormat}");
Console.WriteLine($"formato pedido à captura: {SystemAudioCapture.SampleRate} Hz, {SystemAudioCapture.Channels} canais, 32 bits float (captura por processo, excluindo o PID {Environment.ProcessId})");
Console.WriteLine($"duração: {seconds} s, WAV: {wavPath ?? "não"}");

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

using var _ = capture;
var state = new CaptureState(wavPath is null ? 0 : (seconds + 2) * BytesPerSecondPcm16);
var stopped = new ManualResetEventSlim();
Exception? failure = null;
capture.DataAvailable += state.OnData;
capture.Stopped += e => { failure = e; stopped.Set(); };

var process = Process.GetCurrentProcess();
var cpuStart = process.TotalProcessorTime;
state.StartTimestamp = Stopwatch.GetTimestamp();
try
{
    capture.Start();
}
catch (Exception e)
{
    Console.WriteLine($"não consegui iniciar a captura: {e.GetType().Name}: {e.Message}");
    return 1;
}

long lastEvents = 0, lastBlocks = 0;
for (var t = 1; t <= seconds; t++)
{
    var remaining = state.StartTimestamp + t * Stopwatch.Frequency - Stopwatch.GetTimestamp();
    if (stopped.Wait((int)Math.Max(remaining * 1000 / Stopwatch.Frequency, 0))) break;

    var events = state.Events;
    var blocks = state.Blocks;
    Console.WriteLine($"t={t} s: {events - lastEvents} eventos, {blocks - lastBlocks} blocos, pico {FormatDbfs(state.TakePeak())} dBFS, {(state.IsIdle ? "ocioso" : "ativo")}");
    lastEvents = events;
    lastBlocks = blocks;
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
var clockSeconds = (stopTimestamp - state.StartTimestamp) / (double)Stopwatch.Frequency;

if (failure is not null)
    Console.WriteLine($"a captura terminou com erro aos {clockSeconds:F1} s: {failure.GetType().Name}: {failure.Message}");
else if (endedByError)
    Console.WriteLine($"a captura parou sozinha, sem erro, aos {clockSeconds:F1} s");

state.PrintSummary(stopTimestamp, clockSeconds, cpuSeconds);

if (wavPath is not null)
{
    Directory.CreateDirectory(Path.GetDirectoryName(wavPath)!);
    using var writer = new WaveFileWriter(wavPath, new WaveFormat(PcmBlockFragmenter.SampleRate, 16, PcmBlockFragmenter.Channels));
    writer.Write(state.Wav, 0, state.WavLength);
    Console.WriteLine($"WAV gravado: {wavPath} ({state.WavLength} bytes, {state.WavLength / (double)BytesPerSecondPcm16:F2} s)");
}

return failure is null && !endedByError ? 0 : 1;

static string FormatDbfs(float linear) => linear <= 0f ? "-inf" : LevelMeter.ToDbfs(linear).ToString("F1");

// Todo o estado abaixo é escrito só pela thread de captura. A thread principal lê os contadores vivos por
// Volatile e o resto depois que a captura parou. Nada aloca, bloqueia nem faz E/S por evento.
sealed class CaptureState
{
    private const int MaxTransitions = 256;

    private readonly PcmBlockFragmenter _fragmenter;
    private readonly SilenceDetector _silence = new();
    private readonly long[] _transitions = new long[MaxTransitions];
    private int _transitionCount;
    private bool _wasIdle;

    private long _events, _blocks, _bytes, _minBytes = long.MaxValue, _maxBytes, _zeroEvents, _flaggedSilent;
    private long _firstTimestamp, _lastTimestamp, _sumIntervals, _maxInterval;
    private long _wavDropped;
    private int _peakBits, _idle;

    public CaptureState(int wavCapacity)
    {
        _fragmenter = new PcmBlockFragmenter(OnBlock);
        Wav = new byte[wavCapacity];
        HasWav = wavCapacity > 0;
    }

    public long StartTimestamp;
    public byte[] Wav { get; }
    public int WavLength { get; private set; }
    private bool HasWav { get; }
    public long Events => Volatile.Read(ref _events);
    public long Blocks => Volatile.Read(ref _blocks);
    public bool IsIdle => Volatile.Read(ref _idle) == 1;

    /// <summary>Maior pico linear desde a última chamada.</summary>
    public float TakePeak() => BitConverter.Int32BitsToSingle(Interlocked.Exchange(ref _peakBits, 0));

    public void OnData(ReadOnlySpan<float> samples, bool flaggedSilent)
    {
        var now = Stopwatch.GetTimestamp();
        if (_events == 0)
        {
            _firstTimestamp = now;
        }
        else
        {
            var interval = now - _lastTimestamp;
            _sumIntervals += interval;
            if (interval > _maxInterval) _maxInterval = interval;
        }

        _lastTimestamp = now;

        long bytes = (long)samples.Length * sizeof(float);
        _bytes += bytes;
        if (bytes < _minBytes) _minBytes = bytes;
        if (bytes > _maxBytes) _maxBytes = bytes;
        if (!samples.ContainsAnyExcept(0f)) _zeroEvents++;
        if (flaggedSilent) _flaggedSilent++;

        _fragmenter.Write(samples);
        Volatile.Write(ref _events, _events + 1);
    }

    private void OnBlock(ReadOnlySpan<byte> block)
    {
        // Pico linear não negativo: os bits do float crescem junto com o valor, então dá para comparar como int.
        var bits = BitConverter.SingleToInt32Bits(LevelMeter.Measure(block).Peak);
        int current;
        while (bits > (current = Volatile.Read(ref _peakBits)) && Interlocked.CompareExchange(ref _peakBits, bits, current) != current)
        {
        }

        var idle = _silence.Process(block);
        if (idle != _wasIdle)
        {
            _wasIdle = idle;
            Volatile.Write(ref _idle, idle ? 1 : 0);
            if (_transitionCount < MaxTransitions) _transitions[_transitionCount] = Stopwatch.GetTimestamp();
            _transitionCount++;
        }

        if (HasWav)
        {
            if (WavLength + block.Length <= Wav.Length)
            {
                block.CopyTo(Wav.AsSpan(WavLength));
                WavLength += block.Length;
            }
            else
            {
                _wavDropped++;
            }
        }

        Volatile.Write(ref _blocks, _blocks + 1);
    }

    public void PrintSummary(long stopTimestamp, double clockSeconds, double cpuSeconds)
    {
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        const double BytesPerMs = PcmBlockFragmenter.SampleRate * PcmBlockFragmenter.Channels * sizeof(float) / 1000.0;

        Console.WriteLine("--- resumo ---");
        Console.WriteLine($"eventos de dados: {_events} em {clockSeconds:F2} s de relógio");
        if (_events == 0)
        {
            Console.WriteLine($"nenhum evento recebido: maior período sem evento = {clockSeconds * 1000:F0} ms (a captura inteira)");
        }
        else
        {
            Console.WriteLine($"tamanho dos buffers: mínimo {_minBytes} B ({_minBytes / BytesPerMs:F2} ms), médio {_bytes / (double)_events:F0} B ({_bytes / (double)_events / BytesPerMs:F2} ms), máximo {_maxBytes} B ({_maxBytes / BytesPerMs:F2} ms)");
            if (_events > 1)
                Console.WriteLine($"intervalo entre eventos: médio {Ms(_sumIntervals) / (_events - 1):F2} ms, máximo {Ms(_maxInterval):F2} ms");

            var before = _firstTimestamp - StartTimestamp;
            var after = stopTimestamp - _lastTimestamp;
            Console.WriteLine($"maior período sem evento: {Ms(Math.Max(before, Math.Max(_maxInterval, after))):F2} ms (antes do primeiro {Ms(before):F2} ms, entre eventos {Ms(_maxInterval):F2} ms, depois do último {Ms(after):F2} ms)");
            Console.WriteLine($"eventos com todas as amostras zero: {_zeroEvents} de {_events}; marcados como silêncio pelo Windows: {_flaggedSilent} de {_events}");
        }

        Console.WriteLine($"blocos de {PcmBlockFragmenter.BlockBytes} bytes (5 ms, tamanho fixo): {_blocks} no total, {_blocks / clockSeconds:F1} por segundo de relógio");
        var audioSeconds = _bytes / (PcmBlockFragmenter.SampleRate * PcmBlockFragmenter.Channels * (double)sizeof(float));
        Console.WriteLine($"áudio capturado: {audioSeconds:F3} s contra {clockSeconds:F3} s de relógio (diferença {audioSeconds - clockSeconds:+0.000;-0.000} s)");
        Console.WriteLine($"CPU do processo inteiro: {cpuSeconds / clockSeconds * 100:F2}% de um núcleo ({cpuSeconds:F3} s de CPU em {clockSeconds:F2} s)");

        Console.WriteLine($"mudanças de estado (blocos zerados por {SilenceDetector.DefaultSilentBlocksToIdle} blocos seguidos = ocioso): {_transitionCount}");
        for (var i = 0; i < Math.Min(_transitionCount, MaxTransitions); i++)
            Console.WriteLine($"  {Ms(_transitions[i] - StartTimestamp) / 1000:F3} s: {(i % 2 == 0 ? "ficou ocioso" : "voltou a ativo")}");

        if (_wavDropped > 0) Console.WriteLine($"AVISO: {_wavDropped} blocos não couberam no WAV");
    }
}

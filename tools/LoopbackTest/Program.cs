using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

// Diagnóstico descartável da tarefa 0.5 da Etapa 0. Não faz parte do app.
// Uso: LoopbackTest [segundos]   (padrão 10)
// Só abre WasapiLoopbackCapture no dispositivo de saída padrão e conta eventos.
// Mudo e volume do dispositivo são apenas lidos, nunca alterados: o Marcos muda pelo Windows antes de cada caso.

// A tarefa 0.5 pede WasapiLoopbackCapture, que o NAudio 3.3.0 marca como obsoleta (a nova API é WasapiRecorderBuilder).
#pragma warning disable CS0618

var seconds = args.Length > 0 && int.TryParse(args[0], out var s) && s > 0 ? s : 10;

using var enumerator = new MMDeviceEnumerator();
using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
using var capture = new WasapiLoopbackCapture(device);

string Estado() => $"mudo={device.AudioEndpointVolume.Mute}, volume={device.AudioEndpointVolume.MasterVolumeLevelScalar:P0}";

var format = capture.WaveFormat;
var encoding = format is WaveFormatExtensible ext ? ext.ToStandardWaveFormat().Encoding : format.Encoding;
Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version}");
Console.WriteLine($"dispositivo de saída padrão: {device.FriendlyName}");
Console.WriteLine($"formato: {format.SampleRate} Hz, {format.Channels} canais, {format.BitsPerSample} bits, {encoding}");
Console.WriteLine($"estado no início: {Estado()}");

var gate = new object();
var stamps = new List<double>();
long bytes = 0, signalEvents = 0;
float peak = 0, secondPeak = 0;
var clock = Stopwatch.StartNew();
var stopped = new ManualResetEventSlim();
Exception? failure = null;

capture.DataAvailable += (_, e) =>
{
    var p = Peak(e.Buffer.AsSpan(0, e.BytesRecorded), format.BitsPerSample, encoding);
    lock (gate)
    {
        stamps.Add(clock.Elapsed.TotalMilliseconds);
        bytes += e.BytesRecorded;
        if (p > 0) signalEvents++;
        peak = Math.Max(peak, p);
        secondPeak = Math.Max(secondPeak, p);
    }
};
capture.RecordingStopped += (_, e) => { failure = e.Exception; stopped.Set(); };

capture.StartRecording();
var last = 0;
for (var t = 1; t <= seconds; t++)
{
    Thread.Sleep(1000);
    int count;
    float sp;
    lock (gate)
    {
        count = stamps.Count;
        sp = secondPeak;
        secondPeak = 0;
    }

    Console.WriteLine($"t={t} s: {count - last} eventos no último segundo, pico {sp:F4}, {Estado()}");
    last = count;
}

capture.StopRecording();
stopped.Wait(2000);
Console.WriteLine($"estado no fim: {Estado()}");
if (failure is not null)
{
    Console.WriteLine($"captura terminou com erro: {failure.Message}");
}

lock (gate)
{
    Console.WriteLine($"eventos de dados: {stamps.Count} em {seconds} s");
    if (stamps.Count == 0)
    {
        Console.WriteLine("nenhum evento recebido (silêncio total, sem pacotes)");
        return failure is null ? 0 : 1;
    }

    var perEvent = bytes / (double)stamps.Count;
    Console.WriteLine($"tamanho médio do buffer: {perEvent:F0} bytes ({perEvent / format.AverageBytesPerSecond * 1000:F2} ms de áudio)");
    if (stamps.Count > 1)
    {
        var gaps = stamps.Zip(stamps.Skip(1), (a, b) => b - a).ToList();
        Console.WriteLine($"intervalo entre eventos: min {gaps.Min():F2} ms, média {gaps.Average():F2} ms, max {gaps.Max():F2} ms");
    }

    Console.WriteLine($"eventos com sinal (pico maior que 0): {signalEvents} de {stamps.Count}, pico máximo {peak:F4}");
}

return failure is null ? 0 : 1;

// Pico de amplitude de 0 a 1. Retorna -1 se o formato não for tratado.
static float Peak(ReadOnlySpan<byte> buffer, int bits, WaveFormatEncoding encoding)
{
    float max = 0;
    if (bits == 32 && encoding == WaveFormatEncoding.IeeeFloat)
    {
        foreach (var v in MemoryMarshal.Cast<byte, float>(buffer)) max = Math.Max(max, Math.Abs(v));
    }
    else if (bits == 16)
    {
        foreach (var v in MemoryMarshal.Cast<byte, short>(buffer)) max = Math.Max(max, Math.Abs(v / 32768f));
    }
    else
    {
        return -1;
    }

    return max;
}

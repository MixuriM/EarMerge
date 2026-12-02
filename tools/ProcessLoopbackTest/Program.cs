using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

// Diagnóstico descartável da tarefa 0.6 da Etapa 0. Não faz parte do app.
// Uso: ProcessLoopbackTest [segundos]   (padrão 10)
// Captura o áudio de todos os processos, menos o deste console (modo ExcludeTargetProcessTree com o próprio PID),
// para ver se esse tipo de captura continua com sinal quando o dispositivo de saída está mudo ou com volume 0.
// Mudo e volume do dispositivo padrão são apenas lidos, nunca alterados: o Marcos muda pelo Windows antes de cada caso.

var seconds = args.Length > 0 && int.TryParse(args[0], out var s) && s > 0 ? s : 10;

using var enumerator = new MMDeviceEnumerator();
using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
string Estado() => $"mudo={device.AudioEndpointVolume.Mute}, volume={device.AudioEndpointVolume.MasterVolumeLevelScalar:P0}";

// Na captura por processo não existe formato de mistura do dispositivo: o cliente escolhe.
var format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version}");
Console.WriteLine($"captura por processo, excluindo o PID {Environment.ProcessId}");
Console.WriteLine($"dispositivo de saída padrão (só leitura de mudo e volume): {device.FriendlyName}");
Console.WriteLine($"formato pedido: {format.SampleRate} Hz, {format.Channels} canais, 32 bits float");
Console.WriteLine($"estado no início: {Estado()}");

WasapiRecorder recorder;
try
{
    recorder = await new WasapiRecorderBuilder()
        .WithProcessLoopback((uint)Environment.ProcessId, ProcessLoopbackMode.ExcludeTargetProcessTree)
        .WithFormat(format)
        .BuildAsync();
}
catch (Exception e)
{
    Console.WriteLine($"não consegui abrir a captura por processo: {e.GetType().Name}: {e.Message}");
    return 1;
}

using var rec = recorder;
var gate = new object();
var stamps = new List<double>();
long bytes = 0, signalEvents = 0, silentFlagged = 0;
float peak = 0, secondPeak = 0;
var clock = Stopwatch.StartNew();
var stopped = new ManualResetEventSlim();
Exception? failure = null;

rec.DataAvailable += (buffer, flags, devicePosition, qpcPosition) =>
{
    float p = 0;
    foreach (var v in MemoryMarshal.Cast<byte, float>(buffer)) p = Math.Max(p, Math.Abs(v));
    lock (gate)
    {
        stamps.Add(clock.Elapsed.TotalMilliseconds);
        bytes += buffer.Length;
        if (p > 0) signalEvents++;
        if (flags.HasFlag(AudioClientBufferFlags.Silent)) silentFlagged++;
        peak = Math.Max(peak, p);
        secondPeak = Math.Max(secondPeak, p);
    }
};
rec.RecordingStopped += (_, e) => { failure = e.Exception; stopped.Set(); };

try
{
    rec.StartRecording();
}
catch (Exception e)
{
    Console.WriteLine($"não consegui iniciar a captura: {e.GetType().Name}: {e.Message}");
    return 1;
}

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

rec.StopRecording();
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
    Console.WriteLine($"tamanho médio do buffer: {perEvent:F0} bytes ({perEvent / rec.WaveFormat.AverageBytesPerSecond * 1000:F2} ms de áudio)");
    Console.WriteLine($"eventos marcados como silêncio pelo Windows: {silentFlagged} de {stamps.Count}");
    Console.WriteLine($"eventos com sinal (pico maior que 0): {signalEvents} de {stamps.Count}, pico máximo {peak:F4}");
}

return failure is null ? 0 : 1;

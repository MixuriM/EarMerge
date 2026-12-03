using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

// Diagnóstico descartável da tarefa 0.7 da Etapa 0. Não faz parte do app.
// Uso: CableTest [segundos]   (padrão 5)
// Lista os dispositivos de áudio com o nome exato que o Windows usa, toca um tom de 440 Hz no
// dispositivo de reprodução "CABLE Input" e mede o sinal que chega no dispositivo de gravação "CABLE Output".
// Não muda o dispositivo padrão nem o volume de nada.

var seconds = args.Length > 0 && int.TryParse(args[0], out var s) && s > 0 ? s : 5;

using var enumerator = new MMDeviceEnumerator();
var render = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList();
var capture = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).ToList();

Console.WriteLine($"data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, máquina: {Environment.MachineName}, Windows: {Environment.OSVersion.Version}");
Console.WriteLine("dispositivos de reprodução:");
render.ForEach(d => Console.WriteLine($"  {d.FriendlyName}"));
Console.WriteLine("dispositivos de gravação:");
capture.ForEach(d => Console.WriteLine($"  {d.FriendlyName}"));

var cableIn = render.FirstOrDefault(d => d.FriendlyName.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
var cableOut = capture.FirstOrDefault(d => d.FriendlyName.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase));
if (cableIn is null || cableOut is null)
{
    Console.WriteLine($"VB-Cable não encontrado (CABLE Input: {(cableIn is null ? "não" : "sim")}, CABLE Output: {(cableOut is null ? "não" : "sim")}). Instale e reinicie.");
    return 1;
}

Console.WriteLine($"tom de 440 Hz em: {cableIn.FriendlyName}");
Console.WriteLine($"leitura em: {cableOut.FriendlyName}");

var gate = new object();
long events = 0, signalEvents = 0;
float peak = 0;

using var recorder = new WasapiRecorderBuilder()
    .WithDevice(cableOut)
    .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2))
    .Build();
recorder.DataAvailable += (buffer, flags, devicePosition, qpcPosition) =>
{
    float p = 0;
    foreach (var v in MemoryMarshal.Cast<byte, float>(buffer)) p = Math.Max(p, Math.Abs(v));
    lock (gate)
    {
        events++;
        if (p > 0) signalEvents++;
        peak = Math.Max(peak, p);
    }
};

var tone = new SignalGenerator(48000, 2) { Frequency = 440, Gain = 0.25, Type = SignalGeneratorType.Sin };
using var player = new WasapiPlayerBuilder().WithDevice(cableIn).Build();
player.Init(new SampleToWaveProvider(tone));

recorder.StartRecording();
player.Play();
Thread.Sleep(seconds * 1000);
player.Stop();
recorder.StopRecording();

lock (gate)
{
    Console.WriteLine($"eventos de dados no CABLE Output: {events} em {seconds} s");
    Console.WriteLine($"eventos com sinal (pico maior que 0): {signalEvents} de {events}, pico máximo {peak:F4}");
}

return signalEvents > 0 ? 0 : 2;

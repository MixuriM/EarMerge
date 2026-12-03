using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarMerge.Audio;

/// <summary>
/// Recebe as amostras float entrelaçadas (48000 Hz, 2 canais). O span só vale durante a chamada.
/// <paramref name="flaggedSilent"/> é o aviso de silêncio do próprio Windows para o buffer.
/// </summary>
public delegate void AudioDataHandler(ReadOnlySpan<float> samples, bool flaggedSilent);

/// <summary>
/// Captura o áudio do sistema por processo, excluindo o próprio processo (formato fixo D1: 48000 Hz, 2 canais, float 32 bits).
/// Os eventos rodam na thread de captura do NAudio: não bloquear, não fazer E/S e não guardar o span.
/// Não depende do dispositivo de saída padrão.
/// </summary>
public sealed class SystemAudioCapture : IDisposable
{
    public const int SampleRate = 48000;
    public const int Channels = 2;

    private readonly WasapiRecorder _recorder;
    private bool _disposed;

    private SystemAudioCapture(WasapiRecorder recorder)
    {
        _recorder = recorder;
        _recorder.DataAvailable += OnData;
        _recorder.RecordingStopped += OnStopped;
    }

    /// <summary>Buffer com amostras. Roda na thread de captura.</summary>
    public event AudioDataHandler? DataAvailable;

    /// <summary>Captura parou. A exceção é nula quando foi a pedido (<see cref="Stop"/>), e preenchida quando foi erro.</summary>
    public event Action<Exception?>? Stopped;

    public static async Task<SystemAudioCapture> CreateAsync()
    {
        var format = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);
        var recorder = await new WasapiRecorderBuilder()
            .WithProcessLoopback((uint)Environment.ProcessId, ProcessLoopbackMode.ExcludeTargetProcessTree)
            .WithFormat(format)
            .BuildAsync();
        return new SystemAudioCapture(recorder);
    }

    public void Start() => _recorder.StartRecording();

    /// <summary>Pede a parada. O fim vem pelo evento <see cref="Stopped"/>.</summary>
    public void Stop() => _recorder.StopRecording();

    private void OnData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition) =>
        DataAvailable?.Invoke(MemoryMarshal.Cast<byte, float>(buffer), flags.HasFlag(AudioClientBufferFlags.Silent));

    private void OnStopped(object? sender, StoppedEventArgs e) => Stopped?.Invoke(e.Exception);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _recorder.DataAvailable -= OnData;
        _recorder.RecordingStopped -= OnStopped;
        _recorder.Dispose();
    }
}

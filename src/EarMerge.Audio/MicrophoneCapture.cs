using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarMerge.Audio;

/// <summary>
/// Captura o microfone (D1 e D2 da Etapa 4, parte 2): <c>WasapiRecorderBuilder</c> em modo compartilhado pedindo float 32 bits, 48000 Hz, 2 canais.
/// O motor de áudio do Windows converte taxa e canais sozinho (<c>AutoConvertPcm</c>, documentado no NAudio 3.3.0 em <c>WithFormat</c>): não há
/// reamostrador nem downmix aqui. <c>WasapiCapture</c> está obsoleta no 3.3.0. Se o microfone não aceitar o formato, <see cref="Create"/> ou
/// <see cref="Start"/> lançam e o controlador conta como falha de abertura. Não verificado em microfone real (mono, 44100 Hz, 16 bits).
/// Os eventos rodam na thread de captura do NAudio: não bloquear, não fazer E/S e não guardar o span. Não altera volume, mudo nem dispositivo padrão.
/// </summary>
public sealed class MicrophoneCapture : IDisposable
{
    public const int SampleRate = 48000;
    public const int Channels = 2;

    private readonly MMDevice _device;
    private readonly WasapiRecorder _recorder;
    private bool _disposed;

    private MicrophoneCapture(MMDevice device, WasapiRecorder recorder)
    {
        _device = device;
        _recorder = recorder;
        _recorder.DataAvailable += OnData;
        _recorder.RecordingStopped += OnStopped;
    }

    /// <summary>Amostras float entrelaçadas. <c>flaggedSilent</c> é o aviso de silêncio do Windows: o conteúdo do buffer não vale e deve ser tratado como zeros.</summary>
    public event AudioDataHandler? DataAvailable;

    /// <summary>A captura parou. A exceção é nula quando foi a pedido, e preenchida quando foi erro (microfone removido ou trocado, acesso negado).</summary>
    public event Action<Exception?>? Stopped;

    public string DeviceName => _device.FriendlyName;

    public string DeviceId => _device.ID;

    /// <summary>Latência que o NAudio informa para a captura (<c>WasapiRecorder.LatencyMilliseconds</c>): em modo padrão é o tamanho do buffer configurado, e não um atraso medido. Zero antes do <see cref="Start"/>.</summary>
    public int LatencyMilliseconds => _recorder.LatencyMilliseconds;

    /// <summary>Entrada padrão do sistema (papel Console) quando <paramref name="deviceId"/> é nulo, ou a entrada com esse identificador.</summary>
    public static MicrophoneCapture Create(string? deviceId = null)
    {
        using var enumerator = new MMDeviceEnumerator();
        var device = deviceId is null
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console)
            : enumerator.GetDevice(deviceId);
        WasapiRecorder? recorder = null;
        try
        {
            if (device.DataFlow != DataFlow.Capture)
                throw new ArgumentException("O identificador não é de um dispositivo de entrada.", nameof(deviceId));

            recorder = new WasapiRecorderBuilder()
                .WithDevice(device)
                .WithSharedMode()
                .WithEventSync()
                .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels))
                .Build();
            var format = recorder.WaveFormat;
            if (format.SampleRate != SampleRate || format.Channels != Channels || format.BitsPerSample != 32)
                throw new InvalidOperationException($"O microfone entregaria {format.SampleRate} Hz, {format.Channels} canais, {format.BitsPerSample} bits, e não o formato pedido.");
            return new MicrophoneCapture(device, recorder);
        }
        catch (Exception e)
        {
            recorder?.Dispose();
            device.Dispose();
            if (e is ArgumentException) throw;
            throw new InvalidOperationException($"Não consegui abrir o microfone em {SampleRate} Hz, float 32 bits, {Channels} canais: {e.GetType().Name}: {e.Message}", e);
        }
    }

    public void Start() => _recorder.StartRecording();

    private void OnData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition) =>
        DataAvailable?.Invoke(MemoryMarshal.Cast<byte, float>(buffer), flags.HasFlag(AudioClientBufferFlags.Silent));

    private void OnStopped(object? sender, StoppedEventArgs e) => Stopped?.Invoke(e.Exception);

    /// <summary>Fecha o stream (o indicador de microfone do Windows apaga). Não chamar de dentro de <see cref="DataAvailable"/> nem de <see cref="Stopped"/>.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _recorder.DataAvailable -= OnData;
        _recorder.RecordingStopped -= OnStopped;
        try
        {
            _recorder.Dispose();
        }
        finally
        {
            _device.Dispose();
        }
    }
}

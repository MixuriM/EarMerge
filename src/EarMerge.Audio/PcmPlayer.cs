using System.Diagnostics;
using EarMerge.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarMerge.Audio;

/// <summary>Preenche <paramref name="destination"/> inteiro com PCM 16 bits estéreo de 48000 Hz. <paramref name="nowTicks"/>: <c>Stopwatch.GetTimestamp()</c> da leitura.</summary>
public delegate void PcmFill(Span<byte> destination, long nowTicks);

/// <summary>
/// Toca PCM 16 bits (48000 Hz, 2 canais, little-endian) no dispositivo de saída escolhido (D6): <c>WasapiPlayerBuilder</c>,
/// modo compartilhado, event sync, latência pedida de 30 ms. A saída é puxada: o WASAPI pede áudio e o <see cref="PcmFill"/> (o mixer) responde na hora,
/// sem fila intermediária, porque os jitter buffers são a fila. O modo compartilhado converte 48000 Hz 16 bits estéreo para o formato de mix do
/// dispositivo sozinho (<c>AutoConvertPcm</c>, documentado no NAudio 3.3.0 e no WASAPI): não há reamostrador aqui. Não verificado em dispositivo de 44100 Hz.
/// Não altera volume, mudo nem dispositivo padrão.
/// </summary>
public sealed class PcmPlayer : IDisposable
{
    public const int SampleRate = 48000;
    public const int Channels = 2;
    public const int BytesPerFrame = Channels * sizeof(short);
    public const int RequestedLatencyMilliseconds = 30;

    private readonly MMDevice _device;
    private readonly WasapiPlayer _player;
    private bool _disposed;

    private PcmPlayer(MMDevice device, WasapiPlayer player)
    {
        _device = device;
        _player = player;
        _player.PlaybackStopped += OnStopped;
    }

    /// <summary>Playback parou. A exceção é nula quando foi a pedido, e preenchida quando foi erro. Não chamar <see cref="Dispose"/> de dentro do tratador.</summary>
    public event Action<Exception?>? Stopped;

    public string DeviceName => _device.FriendlyName;

    public string DeviceId => _device.ID;

    /// <summary>Latência efetiva informada pelo player depois do Init (a pedida foi <see cref="RequestedLatencyMilliseconds"/>).</summary>
    public int LatencyMilliseconds => _player.LatencyMilliseconds;

    /// <summary>Saída padrão (Multimedia) quando <paramref name="deviceId"/> é nulo, ou o dispositivo de saída com esse identificador.</summary>
    /// <param name="meter">Recebe, a cada leitura, o tamanho pedido e a duração do <paramref name="fill"/>.</param>
    public static PcmPlayer Create(PcmFill fill, CallbackMeter meter, string? deviceId = null)
    {
        using var enumerator = new MMDeviceEnumerator();
        var device = deviceId is null
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : enumerator.GetDevice(deviceId);
        WasapiPlayer? player = null;
        try
        {
            if (device.DataFlow != DataFlow.Render)
                throw new ArgumentException("O identificador não é de um dispositivo de saída.", nameof(deviceId));

            player = new WasapiPlayerBuilder()
                .WithDevice(device)
                .WithSharedMode()
                .WithEventSync()
                .WithLatency(RequestedLatencyMilliseconds)
                .Build();
            player.Init(new PullProvider(new WaveFormat(SampleRate, 16, Channels), fill, meter));
            return new PcmPlayer(device, player);
        }
        catch (Exception e)
        {
            player?.Dispose();
            device.Dispose();
            if (e is ArgumentException) throw;
            // Mensagem com o que o WASAPI não aceitou: o formato fixo do protocolo contra o formato de mix do dispositivo.
            throw new InvalidOperationException($"Não consegui abrir a saída em {SampleRate} Hz, 16 bits, {Channels} canais: {e.GetType().Name}: {e.Message}", e);
        }
    }

    public void Start() => _player.Play();

    private void OnStopped(object? sender, StoppedEventArgs e) => Stopped?.Invoke(e.Exception);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _player.PlaybackStopped -= OnStopped;
        _player.Dispose();
        _device.Dispose();
    }

    private sealed class PullProvider(WaveFormat format, PcmFill fill, CallbackMeter meter) : IWaveProvider
    {
        public WaveFormat WaveFormat { get; } = format;

        // Thread do WASAPI. Sem alocação: o instante e a duração são longs.
        public int Read(Span<byte> buffer)
        {
            var start = Stopwatch.GetTimestamp();
            fill(buffer, start);
            meter.Record(buffer.Length / BytesPerFrame, Stopwatch.GetTimestamp() - start);
            return buffer.Length;
        }
    }
}

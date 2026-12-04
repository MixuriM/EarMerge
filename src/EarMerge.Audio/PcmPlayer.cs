using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace EarMerge.Audio;

/// <summary>
/// Toca PCM 16 bits (48000 Hz, 2 canais, little-endian) no dispositivo de saída escolhido (D6): <c>WasapiPlayerBuilder</c>,
/// modo compartilhado, event sync, latência pedida de 30 ms. A fila é só um <see cref="BufferedWaveProvider"/> (D7), sem pré-enchimento
/// nem correção de drift, que ficam para a Etapa 3. Estouro da fila descarta o áudio novo. Não altera volume, mudo nem dispositivo padrão.
/// <see cref="AddSamples"/> é chamado por uma thread (a de recepção); a leitura vem da thread do WASAPI.
/// </summary>
public sealed class PcmPlayer : IDisposable
{
    public const int SampleRate = 48000;
    public const int Channels = 2;
    public const int BytesPerFrame = Channels * sizeof(short);
    public const int RequestedLatencyMilliseconds = 30;

    /// <summary>Provisório: duração máxima da fila. Passou disso, descarta. A Etapa 3 mede e decide.</summary>
    public const int MaxQueueMilliseconds = 100;

    private const double BytesPerMillisecond = SampleRate * BytesPerFrame / 1000.0;

    private readonly MMDevice _device;
    private readonly WasapiPlayer _player;
    private readonly QueueProvider _queue;
    private bool _disposed;

    private PcmPlayer(MMDevice device, WasapiPlayer player, QueueProvider queue)
    {
        _device = device;
        _player = player;
        _queue = queue;
        _player.PlaybackStopped += OnStopped;
    }

    /// <summary>Playback parou. A exceção é nula quando foi a pedido, e preenchida quando foi erro.</summary>
    public event Action<Exception?>? Stopped;

    public string DeviceName => _device.FriendlyName;

    /// <summary>Latência efetiva informada pelo player depois do Init (a pedida foi <see cref="RequestedLatencyMilliseconds"/>).</summary>
    public int LatencyMilliseconds => _player.LatencyMilliseconds;

    /// <summary>
    /// Vezes em que a fila tinha menos áudio do que o player pediu (o resto saiu como silêncio) e voltou a receber áudio em até 500 ms.
    /// Esvaziamento que dura mais que isso é tratado como emissor ocioso e não conta.
    /// </summary>
    public long Underruns => _queue.Underruns;

    /// <summary>Vezes em que um bloco chegou com a fila cheia e foi descartado.</summary>
    public long Overflows => _queue.Overflows;

    /// <summary>Saída padrão (Multimedia) quando <paramref name="deviceId"/> é nulo, ou o dispositivo de saída com esse identificador.</summary>
    public static PcmPlayer Create(string? deviceId = null)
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

            var queue = new QueueProvider(new WaveFormat(SampleRate, 16, Channels));
            player = new WasapiPlayerBuilder()
                .WithDevice(device)
                .WithSharedMode()
                .WithEventSync()
                .WithLatency(RequestedLatencyMilliseconds)
                .Build();
            player.Init(queue);
            return new PcmPlayer(device, player, queue);
        }
        catch
        {
            player?.Dispose();
            device.Dispose();
            throw;
        }
    }

    public void Start() => _player.Play();

    /// <summary>Põe o PCM na fila. Sem alocação. Um quadro incompleto no fim é descartado.</summary>
    public void AddSamples(ReadOnlySpan<byte> pcm) => _queue.Add(pcm);

    /// <summary>Mínimo e máximo de áudio na fila, em ms, desde a última chamada. O mínimo é depois de cada leitura do player, o máximo depois de cada bloco que chegou.</summary>
    public void TakeQueueRange(out int minMs, out int maxMs)
    {
        _queue.TakeRange(out var min, out var max);
        minMs = (int)Math.Round(min / BytesPerMillisecond);
        maxMs = (int)Math.Round(max / BytesPerMillisecond);
    }

    private void OnStopped(object? sender, StoppedEventArgs e) => Stopped?.Invoke(e.Exception);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _player.PlaybackStopped -= OnStopped;
        _player.Dispose();
        _device.Dispose();
    }

    private sealed class QueueProvider : IWaveProvider
    {
        private static readonly long GlitchWindowTicks = Stopwatch.Frequency / 2; // 500 ms

        private readonly BufferedWaveProvider _buffer;
        private long _underruns, _overflows, _starvedSince;
        private int _hasData, _minBytes = int.MaxValue, _maxBytes;

        public QueueProvider(WaveFormat format)
        {
            WaveFormat = format;
            _buffer = new BufferedWaveProvider(format, TimeSpan.FromMilliseconds(MaxQueueMilliseconds))
            {
                DiscardOnBufferOverflow = true,
                ReadFully = true,
            };
        }

        public WaveFormat WaveFormat { get; }
        public long Underruns => Interlocked.Read(ref _underruns);
        public long Overflows => Interlocked.Read(ref _overflows);

        // Thread de recepção.
        public void Add(ReadOnlySpan<byte> pcm)
        {
            var length = pcm.Length - pcm.Length % BytesPerFrame;
            if (length == 0) return;

            if (_buffer.BufferLength - _buffer.BufferedBytes < length) Interlocked.Increment(ref _overflows);
            _buffer.AddSamples(pcm[..length]);
            Volatile.Write(ref _maxBytes, Math.Max(Volatile.Read(ref _maxBytes), _buffer.BufferedBytes));
            Volatile.Write(ref _hasData, 1);

            var since = Interlocked.Exchange(ref _starvedSince, 0);
            if (since != 0 && Stopwatch.GetTimestamp() - since < GlitchWindowTicks) Interlocked.Increment(ref _underruns);
        }

        // Thread do WASAPI.
        public int Read(Span<byte> buffer)
        {
            var starved = _buffer.BufferedBytes < buffer.Length;
            var read = _buffer.Read(buffer);
            Volatile.Write(ref _minBytes, Math.Min(Volatile.Read(ref _minBytes), _buffer.BufferedBytes));
            if (starved && Volatile.Read(ref _hasData) == 1)
                Interlocked.CompareExchange(ref _starvedSince, Stopwatch.GetTimestamp(), 0);
            return read;
        }

        public void TakeRange(out int min, out int max)
        {
            min = Interlocked.Exchange(ref _minBytes, int.MaxValue);
            max = Interlocked.Exchange(ref _maxBytes, 0);
            if (min == int.MaxValue) min = _buffer.BufferedBytes; // o player não leu nada neste intervalo
        }
    }
}

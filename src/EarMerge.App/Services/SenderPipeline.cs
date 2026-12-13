using EarMerge.Core;
using EarMerge.Network;

namespace EarMerge.App.Services;

/// <summary>
/// Do áudio capturado ao pacote UDP (Etapa 6, parte 3a, D8), o mesmo caminho do <c>SenderState</c> do <c>tools/SenderTest</c>: blocos de 5 ms em PCM 16 bits, detector de
/// silêncio de 500 ms (bloco ocioso não é enviado e só avança o timestamp) e envio pelo <see cref="UdpAudioSender"/>. O <c>flaggedSilent</c> do Windows não é usado, como no SenderTest
/// (a captura por processo entrega zeros em vez de parar, D6 da Etapa 1). Tudo roda na thread de captura e nada aloca, bloqueia nem faz E/S por bloco; a thread da interface só lê
/// contadores e o nível por operações atômicas.
/// <para>
/// O nível é o MAIOR pico e o MAIOR RMS dos blocos desde a leitura anterior (<see cref="TakeLevel"/>): a tela lê a cada 34 ms e cada bloco tem 5 ms, então ler só o último bloco faria o
/// medidor tremer (escolha minha, sem fonte; o prompt pedia "o último valor atômico").
/// </para>
/// </summary>
public sealed class SenderPipeline
{
    private readonly PcmBlockFragmenter _fragmenter;
    private readonly SilenceDetector _silence = new();
    private readonly PacketBuilder _builder = new(PacketChannel.System);
    private readonly UdpAudioSender _sender;
    private readonly byte[] _packet = new byte[PacketBuilder.MaxPacketBytes];
    private long _blocks, _skippedIdle;
    private int _idle;
    private int _peakBits, _rmsBits; // float de 0 a 1 guardado como int: para floats não negativos a ordem dos bits é a ordem dos valores

    public SenderPipeline(UdpAudioSender sender)
    {
        _sender = sender;
        _fragmenter = new PcmBlockFragmenter(OnBlock);
    }

    public long Blocks => Volatile.Read(ref _blocks);

    public long SkippedIdle => Volatile.Read(ref _skippedIdle);

    /// <summary>Mais de 500 ms de blocos zerados: o áudio não está sendo enviado até voltar o som.</summary>
    public bool IsIdle => Volatile.Read(ref _idle) == 1;

    /// <summary>Entrada da captura (thread de captura).</summary>
    public void OnData(ReadOnlySpan<float> samples, bool flaggedSilent) => _fragmenter.Write(samples);

    /// <summary>Maior pico e maior RMS (de 0 a 1) desde a chamada anterior, e zera.</summary>
    public Level TakeLevel() => new(BitConverter.Int32BitsToSingle(Interlocked.Exchange(ref _peakBits, 0)), BitConverter.Int32BitsToSingle(Interlocked.Exchange(ref _rmsBits, 0)));

    private void OnBlock(ReadOnlySpan<byte> block)
    {
        var idle = _silence.Process(block);
        Volatile.Write(ref _idle, idle ? 1 : 0);

        var level = LevelMeter.Measure(block);
        RaiseTo(ref _peakBits, level.Peak);
        RaiseTo(ref _rmsBits, level.Rms);

        if (idle)
        {
            _builder.SkipBlock();
            Volatile.Write(ref _skippedIdle, _skippedIdle + 1);
        }
        else if (!_sender.Send(_packet.AsSpan(0, _builder.Build(block, _packet))))
        {
            _builder.UndoSequence();
        }

        Volatile.Write(ref _blocks, _blocks + 1);
    }

    private static void RaiseTo(ref int bits, float value)
    {
        var wanted = BitConverter.SingleToInt32Bits(value);
        int seen;
        do
        {
            seen = Volatile.Read(ref bits);
            if (seen >= wanted) return;
        }
        while (Interlocked.CompareExchange(ref bits, wanted, seen) != seen);
    }
}

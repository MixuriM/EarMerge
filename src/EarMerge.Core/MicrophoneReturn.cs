namespace EarMerge.Core;

/// <summary>
/// Envia um pacote pronto ao emissor <paramref name="target"/>. Falso se o envio falhou. Não pode lançar por rede nem por conteúdo.
/// Roda na thread de captura, sob o lock da rota do emissor.
/// </summary>
public delegate bool MicrophonePacketSink(SenderKey target, ReadOnlySpan<byte> packet);

/// <summary>
/// Pipeline do microfone de retorno (Etapa 4, 4.1 e 4.2, sem dispositivo): recebe float de 48000 Hz e 2 canais (D6, sem reamostragem nem downmix),
/// parte em blocos PCM 16 bits de 5 ms com o <see cref="PcmBlockFragmenter"/>, mede o nível e envia cada bloco, pelo canal 2, só aos emissores com a chave
/// ligada (<see cref="MicrophoneRoute"/>). Sem nenhuma chave ligada nada sai. Com o mudo ligado nada sai e só o timestamp avança (D5).
/// <para>
/// <see cref="Write"/> só da thread de captura (o fragmentador e o rascunho do pacote não são thread-safe). <see cref="Muted"/>, <see cref="Level"/> e
/// <see cref="IsSending"/> podem ser lidos e escritos de qualquer thread. Ligar o mudo vale a partir do próximo bloco: um bloco já em montagem ainda sai.
/// Sem alocação por bloco depois do construtor.
/// </para>
/// </summary>
public sealed class MicrophoneReturn
{
    private readonly SenderRegistry _registry;
    private readonly MicrophonePacketSink _sink;
    private readonly PcmBlockFragmenter _fragmenter;
    private readonly byte[] _packet = new byte[PacketBuilder.MaxPacketBytes];
    private readonly Lock _levelGate = new();
    private Level _level;
    private volatile bool _muted;

    public MicrophoneReturn(SenderRegistry registry, MicrophonePacketSink sink)
    {
        _registry = registry;
        _sink = sink;
        _fragmenter = new PcmBlockFragmenter(OnBlock);
    }

    /// <summary>Mudo: não envia nada e avança só o timestamp. O medidor segue medindo (<c>LevelMeter.Measure</c> é puro), e a interface decide como mostrar.</summary>
    public bool Muted
    {
        get => _muted;
        set => _muted = value;
    }

    /// <summary>O microfone está saindo para alguém: há chave ligada e o mudo está desligado. Base do indicador visível do item 4.2.</summary>
    public bool IsSending => !_muted && _registry.AnyMicrophoneEnabled;

    /// <summary>Pico e RMS do último bloco de 5 ms, de 0 a 1.</summary>
    public Level Level
    {
        get
        {
            lock (_levelGate) return _level;
        }
    }

    /// <summary>Entrega amostras entrelaçadas (esquerdo, direito) em float, de qualquer tamanho. Só da thread de captura.</summary>
    public void Write(ReadOnlySpan<float> samples) => _fragmenter.Write(samples);

    private void OnBlock(ReadOnlySpan<byte> block)
    {
        var level = LevelMeter.Measure(block);
        lock (_levelGate) _level = level;

        var muted = _muted;
        foreach (var entry in _registry.Entries)
        {
            if (muted) entry.Microphone.Skip();
            else entry.Microphone.Deliver(entry.Key, block, _packet, _sink);
        }
    }
}

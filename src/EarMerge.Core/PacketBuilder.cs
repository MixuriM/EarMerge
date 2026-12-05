namespace EarMerge.Core;

/// <summary>
/// Monta os pacotes do emissor (D2). A sequência avança só em pacote enviado e dá a volta sem erro.
/// O timestamp (quadros por canal) avança a cada bloco capturado, inclusive nos silenciosos não enviados:
/// salto na sequência é perda, salto só no timestamp é silêncio. Sem alocação. Não é thread-safe.
/// </summary>
public sealed class PacketBuilder(PacketChannel channel, uint firstSequence = 0, uint firstTimestamp = 0)
{
    public const int MaxPacketBytes = PacketHeader.Size + PacketHeader.MaxPayload;

    private const int BytesPerFrame = PacketHeader.SupportedChannels * sizeof(short);

    private uint _sequence = firstSequence;
    private uint _timestamp = firstTimestamp;

    /// <summary>Grava cabeçalho e payload em <paramref name="destination"/> e devolve o tamanho do pacote. Avança a sequência e o timestamp.</summary>
    public int Build(ReadOnlySpan<byte> payload, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, PacketHeader.MaxPayload);
        if (destination.Length < PacketHeader.Size + payload.Length)
            throw new ArgumentException("O destino não comporta o pacote.", nameof(destination));

        new PacketHeader(channel, _sequence, _timestamp, PacketHeader.SupportedSampleRate, PacketHeader.SupportedChannels, PacketHeader.FormatPcm16, (ushort)payload.Length)
            .Write(destination);
        payload.CopyTo(destination[PacketHeader.Size..]);

        unchecked
        {
            _sequence++;
            _timestamp += (uint)(payload.Length / BytesPerFrame);
        }

        return PacketHeader.Size + payload.Length;
    }

    /// <summary>
    /// Devolve o número de sequência do último <see cref="Build"/> quando o envio falhou (D2: a sequência avança só em pacote enviado).
    /// O timestamp não volta: o tempo passou. Chamar no máximo uma vez por <see cref="Build"/>.
    /// </summary>
    public void UndoSequence()
    {
        unchecked
        {
            _sequence--;
        }
    }

    /// <summary>Bloco capturado e não enviado (ocioso): avança só o timestamp, em um bloco de 5 ms.</summary>
    public void SkipBlock()
    {
        unchecked
        {
            _timestamp += PcmBlockFragmenter.FramesPerBlock;
        }
    }
}

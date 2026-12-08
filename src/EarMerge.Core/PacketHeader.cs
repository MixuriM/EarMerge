using System.Buffers.Binary;

namespace EarMerge.Core;

/// <summary>Tipo de canal do pacote (byte 3 do cabeçalho).</summary>
public enum PacketChannel : byte
{
    System = 1,
    Microphone = 2,
    Control = 3,
}

/// <summary>
/// Cabeçalho de 20 bytes do pacote UDP (D1). Campos de mais de um byte em little-endian:
/// 0-1 'E','M' | 2 versão | 3 canal | 4-7 sequência | 8-11 timestamp (quadros por canal) | 12-15 sample rate | 16 canais | 17 formato | 18-19 tamanho do payload.
/// Escrita e leitura sem alocação. <see cref="TryParse"/> nunca lança por conteúdo recebido.
/// </summary>
public readonly record struct PacketHeader(PacketChannel Channel, uint Sequence, uint Timestamp, uint SampleRate, byte Channels, byte Format, ushort PayloadSize)
{
    public const int Size = 20;
    public const int MaxPayload = 1400;
    public const int DefaultPort = 45555; // abaixo de 49152: o Windows exclui intervalos UDP da faixa dinâmica e a 50555 já deu AccessDenied
    public const byte Version = 1;
    public const uint SupportedSampleRate = 48000;
    public const byte SupportedChannels = 2;
    public const byte FormatPcm16 = 1;

    private const byte MarkerE = (byte)'E';
    private const byte MarkerM = (byte)'M';

    /// <summary>Grava os 20 bytes no início de <paramref name="destination"/>. Lança se o destino for menor, erro de quem chama e não de conteúdo recebido.</summary>
    public void Write(Span<byte> destination)
    {
        if (destination.Length < Size)
            throw new ArgumentException($"O destino precisa de {Size} bytes.", nameof(destination));

        destination[0] = MarkerE;
        destination[1] = MarkerM;
        destination[2] = Version;
        destination[3] = (byte)Channel;
        BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], Sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[8..], Timestamp);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[12..], SampleRate);
        destination[16] = Channels;
        destination[17] = Format;
        BinaryPrimitives.WriteUInt16LittleEndian(destination[18..], PayloadSize);
    }

    /// <summary>
    /// Lê e valida o cabeçalho de um datagrama inteiro (D3). Falso, sem exceção, se o pacote tiver menos de 20 bytes,
    /// marcador ou versão errados, canal desconhecido, sample rate, canais ou formato diferentes de 48000, 2 e 1,
    /// payload maior que 1400 ou tamanho declarado diferente do que chegou.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<byte> packet, out PacketHeader header)
    {
        header = default;
        if (packet.Length < Size) return false;
        if (packet[0] != MarkerE || packet[1] != MarkerM || packet[2] != Version) return false;

        var channel = (PacketChannel)packet[3];
        if (channel is not (PacketChannel.System or PacketChannel.Microphone or PacketChannel.Control)) return false;

        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(packet[12..]);
        if (sampleRate != SupportedSampleRate || packet[16] != SupportedChannels || packet[17] != FormatPcm16) return false;

        var payloadSize = BinaryPrimitives.ReadUInt16LittleEndian(packet[18..]);
        if (payloadSize > MaxPayload || payloadSize != packet.Length - Size) return false;

        header = new PacketHeader(
            channel,
            BinaryPrimitives.ReadUInt32LittleEndian(packet[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(packet[8..]),
            sampleRate,
            packet[16],
            packet[17],
            payloadSize);
        return true;
    }
}

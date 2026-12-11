using System.Buffers.Binary;

namespace EarMerge.Core;

/// <summary>Tipo da mensagem do canal de controle (byte 0 do payload).</summary>
public enum ControlType : byte
{
    /// <summary>Emissor para receptor.</summary>
    Ping = 1,

    /// <summary>Receptor para emissor: o ping devolvido.</summary>
    Echo = 2,

    /// <summary>
    /// Emissor para receptor: o nome do emissor (<see cref="SenderName"/>), de tamanho variável. Não é um <see cref="ControlMessage"/>:
    /// <see cref="ControlMessage.TryParse"/> não o lê, e o receptor nunca responde a ele.
    /// </summary>
    Name = 3,
}

/// <summary>
/// Payload do canal 3 (controle), tamanho fixo de <see cref="PayloadSize"/> bytes, little-endian:
/// 0 tipo | 1-4 identificador do ping | 5-12 instante de envio do emissor em ticks de <c>Stopwatch</c> | 13-16 último RTT medido pelo emissor em microssegundos
/// (<see cref="RttNotMeasured"/> se ainda não mediu). O receptor só devolve o instante, nunca o interpreta: quem mede é o relógio do emissor.
/// O eco tem exatamente o tamanho do ping, então o receptor não amplifica tráfego. <see cref="TryParse"/> nunca lança por conteúdo recebido.
/// </summary>
public readonly record struct ControlMessage(ControlType Type, uint Id, long SentTicks, uint RttMicros)
{
    public const int PayloadSize = 17;

    /// <summary>Valor reservado em <see cref="RttMicros"/>: o emissor ainda não mediu (ou perdeu a medida).</summary>
    public const uint RttNotMeasured = uint.MaxValue;

    /// <summary>Grava os <see cref="PayloadSize"/> bytes no início de <paramref name="destination"/>. Lança se o destino for menor (erro de quem chama).</summary>
    public void Write(Span<byte> destination)
    {
        if (destination.Length < PayloadSize)
            throw new ArgumentException($"O destino precisa de {PayloadSize} bytes.", nameof(destination));

        destination[0] = (byte)Type;
        BinaryPrimitives.WriteUInt32LittleEndian(destination[1..], Id);
        BinaryPrimitives.WriteInt64LittleEndian(destination[5..], SentTicks);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[13..], RttMicros);
    }

    /// <summary>Lê um payload inteiro. Falso, sem exceção, se o tamanho não for exatamente o fixo (maior também é inválido) ou o tipo for desconhecido.</summary>
    public static bool TryParse(ReadOnlySpan<byte> payload, out ControlMessage message)
    {
        message = default;
        if (payload.Length != PayloadSize || payload[0] is not ((byte)ControlType.Ping or (byte)ControlType.Echo)) return false;

        message = new ControlMessage(
            (ControlType)payload[0],
            BinaryPrimitives.ReadUInt32LittleEndian(payload[1..]),
            BinaryPrimitives.ReadInt64LittleEndian(payload[5..]),
            BinaryPrimitives.ReadUInt32LittleEndian(payload[13..]));
        return true;
    }

    /// <summary>O mesmo conteúdo com o tipo trocado para eco.</summary>
    public ControlMessage ToEcho() => this with { Type = ControlType.Echo };
}

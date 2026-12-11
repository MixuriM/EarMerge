using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace EarMerge.Core;

/// <summary>
/// Mensagem de nome do emissor no canal 3 (Etapa 6, parte 2a, D7): tipo <see cref="ControlType.Name"/> no byte 0 e o nome em UTF-8 de 1 a <see cref="MaxNameBytes"/> bytes
/// no resto, sem terminador (tamanho variável, ao contrário do ping de 17 bytes, que não muda). É texto que chega pela rede: <see cref="TryDecode"/> nunca lança,
/// recusa UTF-8 inválido e tamanho fora do limite e tira controles, marcas de direção de texto e outros caracteres invisíveis antes de o nome chegar à interface.
/// O receptor nunca responde a esta mensagem, então ela não amplifica tráfego.
/// <para>
/// O limite de 32 bytes e o intervalo de reenvio são escolha do projeto, sem fonte: o <c>Environment.MachineName</c> costuma ter até 15 caracteres.
/// </para>
/// </summary>
public static class SenderName
{
    /// <summary>Limite do nome em bytes UTF-8 (escolha do projeto, sem fonte).</summary>
    public const int MaxNameBytes = 32;

    /// <summary>Tamanho máximo do payload: o byte do tipo mais o nome.</summary>
    public const int MaxPayloadBytes = 1 + MaxNameBytes;

    /// <summary>O payload começa com o tipo de nome (não valida o resto).</summary>
    public static bool IsNameMessage(ReadOnlySpan<byte> payload) => payload.Length > 0 && payload[0] == (byte)ControlType.Name;

    /// <summary>
    /// Grava a mensagem no início de <paramref name="destination"/> (precisa de <see cref="MaxPayloadBytes"/> bytes) e devolve o tamanho, ou 0 se o nome é nulo ou
    /// fica vazio depois da limpeza. Corta no limite sem partir um caractere.
    /// </summary>
    public static int Write(string? name, Span<byte> destination)
    {
        if (destination.Length < MaxPayloadBytes)
            throw new ArgumentException($"O destino precisa de {MaxPayloadBytes} bytes.", nameof(destination));

        var length = 0;
        if (name is not null)
        {
            foreach (var rune in Clean(name).EnumerateRunes())
            {
                if (length + rune.Utf8SequenceLength > MaxNameBytes) break;
                length += rune.EncodeToUtf8(destination[(1 + length)..]);
            }
        }

        if (length == 0) return 0;
        destination[0] = (byte)ControlType.Name;
        return 1 + length;
    }

    /// <summary>O nome limpo, ou nulo se a mensagem é inválida (tipo, tamanho, UTF-8) ou se nada sobra depois da limpeza. Nunca lança.</summary>
    public static string? TryDecode(ReadOnlySpan<byte> payload)
    {
        if (!IsNameMessage(payload) || payload.Length < 2 || payload.Length > MaxPayloadBytes) return null;

        var body = payload[1..];
        if (!Utf8.IsValid(body)) return null;

        var clean = Clean(Encoding.UTF8.GetString(body));
        return clean.Length == 0 ? null : clean;
    }

    // Fora: controles (C0 e C1, inclui quebras de linha), formato (marcas e isolamentos de direção, largura zero), separadores de linha e parágrafo,
    // uso privado e não atribuídos. As pontas são aparadas.
    private static string Clean(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned) continue;
            builder.Append(rune.ToString());
        }

        return builder.ToString().Trim();
    }
}

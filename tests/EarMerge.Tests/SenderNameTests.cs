using System.Text;
using EarMerge.Core;

namespace EarMerge.Tests;

// Nome do emissor (Etapa 6, parte 2a, D7): texto vindo da rede, então limitado, limpo e sem exceção por conteúdo.
public class SenderNameTests
{
    private static byte[] Payload(string nome)
    {
        var bytes = new byte[1 + Encoding.UTF8.GetByteCount(nome)];
        bytes[0] = (byte)ControlType.Name;
        Encoding.UTF8.GetBytes(nome, bytes.AsSpan(1));
        return bytes;
    }

    private static byte[] Payload(params byte[] corpo) => [(byte)ControlType.Name, .. corpo];

    [Theory]
    [InlineData("NOTEBOOK-MARCOS")]
    [InlineData("João")]
    public void Escreve_e_le_o_mesmo_nome(string nome)
    {
        var destino = new byte[SenderName.MaxPayloadBytes];

        var tamanho = SenderName.Write(nome, destino);

        Assert.True(SenderName.IsNameMessage(destino.AsSpan(0, tamanho)));
        Assert.Equal(nome, SenderName.TryDecode(destino.AsSpan(0, tamanho)));
    }

    [Fact]
    public void Nome_longo_corta_em_32_bytes_sem_partir_caractere()
    {
        var acentos = new byte[SenderName.MaxPayloadBytes];
        var emojis = new byte[SenderName.MaxPayloadBytes];

        var tamanho = SenderName.Write(new string('é', 40), acentos); // 2 bytes cada
        var tamanhoEmoji = SenderName.Write(new string('a', 31) + "😀", emojis); // o par substituto não cabe no byte 32

        Assert.Equal(1 + 32, tamanho);
        Assert.Equal(new string('é', 16), SenderName.TryDecode(acentos.AsSpan(0, tamanho)));
        Assert.Equal(1 + 31, tamanhoEmoji);
        Assert.Equal(new string('a', 31), SenderName.TryDecode(emojis.AsSpan(0, tamanhoEmoji)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Nome_vazio_nao_escreve_nada(string? nome) =>
        Assert.Equal(0, SenderName.Write(nome, new byte[SenderName.MaxPayloadBytes]));

    [Fact]
    public void Escrever_exige_destino_do_tamanho_maximo()
    {
        Assert.Throws<ArgumentException>(() => SenderName.Write("a", new byte[SenderName.MaxPayloadBytes - 1]));
    }

    [Fact]
    public void So_o_tipo_3_e_mensagem_de_nome()
    {
        Assert.True(SenderName.IsNameMessage([3, 65]));
        Assert.False(SenderName.IsNameMessage([1, 65]));
        Assert.False(SenderName.IsNameMessage([]));
    }

    [Fact]
    public void Mensagem_de_nome_nunca_e_lida_como_ping_nem_eco()
    {
        var payload = new byte[ControlMessage.PayloadSize];
        payload[0] = (byte)ControlType.Name;

        Assert.False(ControlMessage.TryParse(payload, out _));
    }

    [Fact]
    public void Tamanho_errado_e_invalido()
    {
        Assert.Null(SenderName.TryDecode([]));
        Assert.Null(SenderName.TryDecode([3])); // sem corpo
        Assert.Null(SenderName.TryDecode(Payload(new string('a', SenderName.MaxNameBytes + 1)))); // um byte a mais que o limite
        Assert.NotNull(SenderName.TryDecode(Payload(new string('a', SenderName.MaxNameBytes))));
        Assert.Null(SenderName.TryDecode([1, 65])); // outro tipo
    }

    [Theory]
    [InlineData(0xFF)] // byte que nunca aparece em UTF-8
    [InlineData(0x80)] // continuação sem início
    public void Utf8_invalido_e_recusado(byte ruim) => Assert.Null(SenderName.TryDecode(Payload((byte)'a', ruim, (byte)'b')));

    [Fact]
    public void Utf8_sobrelongo_e_truncado_sao_recusados()
    {
        Assert.Null(SenderName.TryDecode(Payload(0xC0, 0x80))); // NUL sobrelongo
        Assert.Null(SenderName.TryDecode(Payload((byte)'a', 0xE2, 0x82))); // sequência cortada no fim
        Assert.Null(SenderName.TryDecode(Payload(0xED, 0xA0, 0x80))); // substituto isolado
    }

    [Theory]
    [InlineData("a\u0007b", "ab")] // controle C0
    [InlineData("a\u0085b", "ab")] // controle C1
    [InlineData("a\r\nb", "ab")]
    [InlineData("‮evil", "evil")] // direção de texto (substituição da direita para a esquerda)
    [InlineData("a⁦b⁩", "ab")] // isolamentos de direção
    [InlineData("a‏b", "ab")] // marca da direita para a esquerda
    [InlineData("a​b", "ab")] // espaço de largura zero
    [InlineData("  nome  ", "nome")]
    public void Controle_e_direcao_saem_e_as_pontas_sao_aparadas(string entrada, string esperado) =>
        Assert.Equal(esperado, SenderName.TryDecode(Payload(entrada)));

    [Theory]
    [InlineData("\u0007\u0008")]
    [InlineData("‮‏")]
    [InlineData("  ")]
    public void Nome_que_fica_vazio_depois_da_limpeza_e_recusado(string entrada) =>
        Assert.Null(SenderName.TryDecode(Payload(entrada)));

    [Fact]
    public void Lixo_aleatorio_nunca_lanca()
    {
        var rng = new Random(1234);
        for (var i = 0; i < 5000; i++)
        {
            var bytes = new byte[rng.Next(0, 60)];
            rng.NextBytes(bytes);
            if (bytes.Length > 0 && i % 2 == 0) bytes[0] = (byte)ControlType.Name;

            var nome = SenderName.TryDecode(bytes);

            if (nome is null) continue;
            Assert.True(nome.Length <= SenderName.MaxNameBytes);
            Assert.DoesNotContain(nome, char.IsControl);
        }
    }
}

using EarMerge.Core;

namespace EarMerge.Tests;

public class ControlEchoResponderTests
{
    private const long Tps = 1000;

    private static byte[] Ping(uint id = 1, long instante = 100, uint rtt = 5000)
    {
        var bytes = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, id, instante, rtt).Write(bytes);
        return bytes;
    }

    [Fact]
    public void Ping_valido_gera_eco_do_mesmo_tamanho_com_os_campos_devolvidos()
    {
        var resposta = new byte[ControlMessage.PayloadSize];
        var responsavel = new ControlEchoResponder(Tps);

        var tamanho = responsavel.Respond(Ping(77, 123456, 4242), 0, resposta);

        Assert.Equal(ControlMessage.PayloadSize, tamanho);
        Assert.True(ControlMessage.TryParse(resposta, out var eco));
        Assert.Equal(new ControlMessage(ControlType.Echo, 77, 123456, 4242), eco);
        Assert.Equal(1, responsavel.Answered);
    }

    [Fact]
    public void Resposta_nunca_e_maior_que_o_pedido_nem_copia_o_excedente()
    {
        var resposta = new byte[64];
        Array.Fill(resposta, (byte)0xAA);
        var responsavel = new ControlEchoResponder(Tps);
        var maior = new byte[ControlMessage.PayloadSize + 1];
        Ping().CopyTo(maior, 0);
        maior[^1] = 0x55;

        var tamanho = responsavel.Respond(maior, 0, resposta);

        Assert.Equal(0, tamanho); // decisão: payload maior que o fixo é inválido, não vira eco menor
        Assert.All(resposta, b => Assert.Equal(0xAA, b));
        Assert.Equal(1, responsavel.Invalid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(ControlMessage.PayloadSize - 1)]
    [InlineData(ControlMessage.PayloadSize + 1)]
    [InlineData(1400)]
    public void Tamanho_errado_nao_responde_e_conta_como_invalido(int tamanho)
    {
        var responsavel = new ControlEchoResponder(Tps);

        Assert.Equal(0, responsavel.Respond(new byte[tamanho], 0, new byte[64]));

        Assert.Equal(1, responsavel.Invalid);
        Assert.Equal(0, responsavel.Answered);
        Assert.Equal(0, responsavel.Throttled);
    }

    [Fact]
    public void Tipo_desconhecido_e_eco_no_lugar_de_ping_nao_respondem()
    {
        var responsavel = new ControlEchoResponder(Tps);
        var desconhecido = Ping();
        desconhecido[0] = 9;
        var eco = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Echo, 1, 1, 1).Write(eco);

        Assert.Equal(0, responsavel.Respond(desconhecido, 0, new byte[64]));
        Assert.Equal(0, responsavel.Respond(eco, 0, new byte[64])); // sem isto dois receptores trocariam ecos para sempre

        Assert.Equal(2, responsavel.Invalid);
    }

    [Fact]
    public void Bytes_aleatorios_nunca_lancam_e_nunca_geram_resposta_maior_que_o_recebido()
    {
        var aleatorio = new Random(777);
        var responsavel = new ControlEchoResponder(Tps);
        var resposta = new byte[64];
        for (var i = 0; i < 20_000; i++)
        {
            var recebido = new byte[aleatorio.Next(0, 1401)];
            aleatorio.NextBytes(recebido);

            var tamanho = responsavel.Respond(recebido, i, resposta);

            Assert.True(tamanho == 0 || (tamanho == ControlMessage.PayloadSize && recebido.Length == tamanho));
        }

        Assert.Equal(20_000, responsavel.Invalid + responsavel.Answered + responsavel.Throttled + responsavel.NamesIgnored);
    }

    [Fact]
    public void Excedente_ao_limite_de_taxa_e_descartado_e_contado_mesmo_com_origens_diferentes()
    {
        var responsavel = new ControlEchoResponder(Tps);
        var resposta = new byte[64];
        var respondidos = 0;

        for (var i = 0; i < 500; i++) // 500 pings no mesmo instante, como um atacante que forja origens
            if (responsavel.Respond(Ping((uint)i), 0, resposta) > 0) respondidos++;

        Assert.Equal(ControlEchoResponder.EchosPerSecond, respondidos);
        Assert.Equal(500 - ControlEchoResponder.EchosPerSecond, responsavel.Throttled);
        Assert.Equal(0, responsavel.Invalid);
    }

    [Fact]
    public void Resposta_pequena_demais_e_erro_de_quem_chama_e_nao_de_conteudo()
    {
        var responsavel = new ControlEchoResponder(Tps);

        Assert.Throws<ArgumentException>(() => responsavel.Respond(Ping(), 0, new byte[ControlMessage.PayloadSize - 1]));
    }

    [Fact]
    public void Responder_nao_aloca()
    {
        var resposta = new byte[64];
        var ping = Ping();
        var responsavel = new ControlEchoResponder(Tps);
        var invalido = new byte[3];
        for (var i = 0; i < 100; i++) responsavel.Respond(ping, i * 1000, resposta);

        var alocado = AllocationProbe.Measure(() =>
        {
            for (var i = 0; i < 10_000; i++)
            {
                responsavel.Respond(ping, i * 1000, resposta);
                responsavel.Respond(invalido, i * 1000, resposta);
            }
        });

        Assert.Equal(0, alocado);
    }
}

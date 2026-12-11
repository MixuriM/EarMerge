using System.Text;
using EarMerge.Core;

namespace EarMerge.Tests;

// Nome do emissor no registro (Etapa 6, parte 2a, D7). Tempo virtual: 1000 ticks por segundo.
public class SenderRegistryNameTests
{
    private const long Tps = 1000;

    private static SenderKey Chave(uint ip, ushort porta) => new(ip, porta);

    private static SenderRegistry Novo() => new(30, Tps);

    private static bool Ping(SenderRegistry registro, SenderKey chave, long agora)
    {
        var payload = new byte[ControlMessage.PayloadSize];
        new ControlMessage(ControlType.Ping, 1, agora, ControlMessage.RttNotMeasured).Write(payload);
        return registro.Push(chave, Cabecalho(payload.Length), payload, agora);
    }

    private static bool Nome(SenderRegistry registro, SenderKey chave, string nome, long agora)
    {
        var payload = new byte[SenderName.MaxPayloadBytes];
        var tamanho = SenderName.Write(nome, payload);
        return registro.Push(chave, Cabecalho(tamanho), payload.AsSpan(0, tamanho), agora);
    }

    private static PacketHeader Cabecalho(int tamanho) => JitterTestSupport.Header(0, 0, tamanho) with { Channel = PacketChannel.Control };

    private static string? NomeDe(SenderRegistry registro, SenderKey chave, long agora) =>
        registro.GetSnapshots(agora, 0).Single(s => s.Key == chave).Name;

    [Fact]
    public void Emissor_registrado_pelo_ping_mostra_o_nome_no_retrato()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);

        Assert.True(Nome(registro, a, "NOTEBOOK", 10));

        Assert.Equal("NOTEBOOK", NomeDe(registro, a, 20));
        Assert.Equal(1, registro.NameUpdates);
    }

    [Fact]
    public void Emissor_sem_nome_fica_com_nome_nulo_para_cair_no_IP_e_porta()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);

        Assert.Null(NomeDe(registro, a, 10));
    }

    [Fact]
    public void Nome_de_chave_desconhecida_nao_cria_entrada()
    {
        var registro = Novo();

        Assert.False(Nome(registro, Chave(9, 9), "FORJADO", 0));

        Assert.Equal(0, registro.Count);
        Assert.Equal(1, registro.NameRejected);
    }

    [Fact]
    public void Nome_nao_renova_a_vida_do_emissor()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);
        Nome(registro, a, "A", 5000);
        Nome(registro, a, "B", 9000);

        registro.Sweep(10_500); // 10 s depois do único ping

        Assert.Equal(0, registro.Count);
    }

    [Fact]
    public void Mesmo_nome_repetido_nao_conta_como_atualizacao()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);

        for (var t = 0; t < 5; t++)
        {
            Ping(registro, a, t * 5000); // o ping mantém o emissor vivo; o nome sozinho não
            Assert.True(Nome(registro, a, "NOTEBOOK", t * 5000));
        }

        Assert.Equal(1, registro.NameUpdates);
        Assert.Equal(0, registro.NameRejected);
    }

    [Fact]
    public void Troca_de_nome_rapida_demais_e_recusada_e_depois_de_1_s_vale()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);
        Nome(registro, a, "UM", 0);

        Assert.False(Nome(registro, a, "DOIS", 500));
        Assert.Equal("UM", NomeDe(registro, a, 600));
        Assert.Equal(1, registro.NameRejected);

        Assert.True(Nome(registro, a, "DOIS", 1000));
        Assert.Equal("DOIS", NomeDe(registro, a, 1100));
    }

    [Fact]
    public void Nome_invalido_mantem_o_anterior_e_e_contado()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);
        Nome(registro, a, "BOM", 0);
        var ruim = new byte[] { (byte)ControlType.Name, 0xFF, 0xFE };

        Assert.False(registro.Push(a, Cabecalho(ruim.Length), ruim, 5000));

        Assert.Equal("BOM", NomeDe(registro, a, 5100));
        Assert.Equal(1, registro.NameRejected);
        Assert.Equal(0, registro.ControlInvalid); // nome não é controle inválido
    }

    [Fact]
    public void Nome_com_controle_chega_limpo_na_interface()
    {
        var registro = Novo();
        var a = Chave(1, 1);
        Ping(registro, a, 0);
        var payload = new byte[1 + Encoding.UTF8.GetByteCount("‮bom\u0007")];
        payload[0] = (byte)ControlType.Name;
        Encoding.UTF8.GetBytes("‮bom\u0007", payload.AsSpan(1));

        registro.Push(a, Cabecalho(payload.Length), payload, 10);

        Assert.Equal("bom", NomeDe(registro, a, 20));
    }

    [Fact]
    public void O_receptor_nunca_responde_a_um_nome_e_nao_o_conta_como_invalido()
    {
        var responsavel = new ControlEchoResponder(Tps);
        var payload = new byte[SenderName.MaxPayloadBytes];
        var tamanho = SenderName.Write("NOTEBOOK", payload);

        var resposta = responsavel.Respond(payload.AsSpan(0, tamanho), 0, new byte[ControlMessage.PayloadSize]);

        Assert.Equal(0, resposta);
        Assert.Equal(0, responsavel.Invalid);
        Assert.Equal(0, responsavel.Answered);
        Assert.Equal(1, responsavel.NamesIgnored);
    }
}

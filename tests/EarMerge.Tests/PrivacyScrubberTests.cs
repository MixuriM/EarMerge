using EarMerge.App.Services;

namespace EarMerge.Tests;

// Limpeza de dados pessoais do log e do diagnóstico (Etapa 6, parte 3b, D6): o repositório é público e o Marcos cola diagnóstico em issues.
public class PrivacyScrubberTests
{
    private static readonly PrivacyScrubber Limpador = new("MarcosCastelli", "NOTEBOOK-MARCOS", @"C:\Users\MarcosCastelli");

    [Theory]
    [InlineData("conectado a 192.168.0.107:45555", "conectado a <ip>:45555")]
    [InlineData("origem 10.0.0.2.", "origem <ip>.")]
    [InlineData("de 192.168.0.137 para 192.168.0.107", "de <ip> para <ip>")]
    [InlineData("fe80::1c2d:3e4f:5a6b:7c8d recebeu", "<ip> recebeu")]
    [InlineData("2001:db8:0:0:0:0:0:1 ok", "<ip> ok")]
    public void Troca_enderecos_ip_por_marcador(string entrada, string esperado) => Assert.Equal(esperado, Limpador.Clean(entrada));

    [Theory]
    [InlineData("Windows 10.0.26300.0")]
    [InlineData("versão 0.4.0")]
    [InlineData("12:34:56 captura aberta")]
    [InlineData("1.2.3.4.5 não é endereço")]
    public void Nao_troca_versao_nem_hora(string entrada) => Assert.Equal(entrada, Limpador.Clean(entrada));

    [Fact]
    public void Troca_identificador_de_dispositivo_de_audio()
    {
        var saida = Limpador.Clean("saída {0.0.0.00000000}.{8e7bd3a1-1c2d-4e5f-9a6b-7c8d9e0f1a2b} aberta");

        Assert.Equal("saída <dispositivo> aberta", saida);
    }

    [Fact]
    public void Troca_perfil_usuario_e_maquina_sem_diferenciar_maiusculas()
    {
        var saida = Limpador.Clean(@"falha em C:\Users\MarcosCastelli\AppData\Roaming\EarMerge por marcoscastelli em notebook-marcos");

        Assert.Equal(@"falha em <perfil>\AppData\Roaming\EarMerge por <usuario> em <maquina>", saida);
        Assert.DoesNotContain("Marcos", saida, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Nome_curto_nao_e_trocado_para_nao_estragar_outras_palavras()
    {
        var curto = new PrivacyScrubber("ab", "pc", "");

        Assert.Equal("abacaxi no pc", curto.Clean("abacaxi no pc"));
    }

    [Fact]
    public void Nome_so_e_trocado_como_palavra_inteira()
    {
        var saida = Limpador.Clean("MarcosCastelli2 e xMarcosCastelli");

        Assert.Equal("MarcosCastelli2 e xMarcosCastelli", saida);
    }

    [Fact]
    public void Texto_vazio_volta_vazio() => Assert.Equal("", Limpador.Clean(""));

    [Fact]
    public void Cada_palavra_do_nome_do_usuario_sai_tambem_num_nome_de_dispositivo()
    {
        var scrubber = new PrivacyScrubber("Ana Souza", "PC-DA-ANA", @"C:\Users\Ana Souza");

        var limpo = scrubber.Clean("'Fone de Ana (Air Buds)' e 'Caixa Souza' não restaurei");

        Assert.Equal("'Fone de <usuario> (Air Buds)' e 'Caixa <usuario>' não restaurei", limpo);
    }

    [Fact]
    public void Palavra_curta_do_nome_do_usuario_nao_troca_pedaco_de_outra_palavra()
    {
        var scrubber = new PrivacyScrubber("Jo da Silva", "PC", @"C:\Users\Jo");

        Assert.Equal("Josué e <usuario>", scrubber.Clean("Josué e Silva"));
    }

    [Fact]
    public void Maquina_com_palavra_do_usuario_sai_inteira_como_maquina()
    {
        var scrubber = new PrivacyScrubber("Marcos Castelli", "NOTEBOOK-MARCOS", @"C:\Users\Marcos Castelli");

        Assert.Equal("<maquina> e 'Fone de <usuario>'", scrubber.Clean("NOTEBOOK-MARCOS e 'Fone de Marcos'"));
    }
}

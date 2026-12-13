using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 4, parte 2 (D6, D7, D8): escolha do dispositivo do VB-Cable e anti-laço, lógica pura, sem dispositivo real.
public class VirtualCableTests
{
    private static AudioEndpoint Ponto(string id, string nome) => new(id, nome);

    private static readonly AudioEndpoint CableInput = Ponto("in", "CABLE Input (VB-Audio Virtual Cable)");
    private static readonly AudioEndpoint CableOutput = Ponto("out", "CABLE Output (VB-Audio Virtual Cable)");
    private static readonly AudioEndpoint Cable16 = Ponto("in16", "CABLE In 16ch (VB-Audio Virtual Cable)");
    private static readonly AudioEndpoint Alto = Ponto("alto", "Alto-falantes (Realtek(R) Audio)");
    private static readonly AudioEndpoint Mic = Ponto("mic", "Microfone (Realtek(R) Audio)");

    // ---- D6: achar o dispositivo ----

    [Fact]
    public void Acha_Input_nas_saidas_e_Output_nas_entradas_e_registra_os_nomes()
    {
        var scan = VirtualCable.Scan([Alto, CableInput], [Mic, CableOutput]);

        Assert.True(scan.HasInput);
        Assert.True(scan.HasOutput);
        Assert.Equal("in", scan.Input!.Value.Id);
        Assert.Equal("out", scan.Output!.Value.Id);
        Assert.Equal([CableInput.Name, CableOutput.Name], scan.Names);
    }

    [Fact]
    public void Nunca_confunde_o_CABLE_In_16ch_com_o_Input()
    {
        var scan = VirtualCable.Scan([Cable16, Alto], []);

        Assert.False(scan.HasInput);
        Assert.Null(scan.Input);
        Assert.Equal([Cable16.Name], scan.Names); // aparece no registro, mas não é escolhido
    }

    [Fact]
    public void Com_o_16ch_e_o_Input_juntos_escolhe_o_Input_em_qualquer_ordem()
    {
        Assert.Equal("in", VirtualCable.Scan([Cable16, CableInput], []).Input!.Value.Id);
        Assert.Equal("in", VirtualCable.Scan([CableInput, Cable16], []).Input!.Value.Id);
    }

    [Fact]
    public void Nao_diferencia_maiusculas_de_minusculas()
    {
        var scan = VirtualCable.Scan([Ponto("a", "cable input (vb-audio virtual cable)")], [Ponto("b", "CABLE OUTPUT (VB-Audio Virtual Cable)")]);

        Assert.True(scan.HasInput);
        Assert.True(scan.HasOutput);
    }

    [Fact]
    public void Sem_o_VB_Cable_nada_e_encontrado_e_a_lista_de_nomes_fica_vazia()
    {
        var scan = VirtualCable.Scan([Alto], [Mic]);

        Assert.False(scan.HasInput);
        Assert.False(scan.HasOutput);
        Assert.Empty(scan.Names);
    }

    [Fact]
    public void Output_so_vale_entre_as_entradas_e_Input_so_entre_as_saidas()
    {
        var scan = VirtualCable.Scan([CableOutput], [CableInput]); // trocados de lugar

        Assert.False(scan.HasInput);
        Assert.False(scan.HasOutput);
    }

    [Fact]
    public void So_o_Input_instalado_informa_Input_sem_Output()
    {
        var scan = VirtualCable.Scan([CableInput], [Mic]);

        Assert.True(scan.HasInput);
        Assert.False(scan.HasOutput);
    }

    // ---- D7: anti-laço ----

    [Fact]
    public void Sem_Input_a_decisao_e_NoCable_mesmo_com_padroes_definidos()
    {
        var scan = VirtualCable.Scan([Alto], [Mic]);

        Assert.Equal(CableReturnDecision.NoCable, VirtualCable.Decide(scan, new DefaultRenderIds("alto", "alto", "alto")));
    }

    [Theory]
    [InlineData("in", null, null)]
    [InlineData(null, "in", null)]
    [InlineData(null, null, "in")]
    [InlineData("in", "in", "in")]
    [InlineData("alto", "alto", "in")]
    public void Input_padrao_em_qualquer_papel_recusa_o_retorno(string? console, string? multimedia, string? comunicacao)
    {
        var scan = VirtualCable.Scan([Alto, CableInput], []);

        Assert.Equal(CableReturnDecision.RefusedLoop, VirtualCable.Decide(scan, new DefaultRenderIds(console, multimedia, comunicacao)));
    }

    [Fact]
    public void Input_que_nao_e_padrao_em_nenhum_papel_pode_tocar()
    {
        var scan = VirtualCable.Scan([Alto, CableInput], []);

        Assert.Equal(CableReturnDecision.Play, VirtualCable.Decide(scan, new DefaultRenderIds("alto", "alto", "alto")));
    }

    [Fact]
    public void Sem_nenhum_padrao_definido_nao_ha_laco_e_pode_tocar()
    {
        var scan = VirtualCable.Scan([CableInput], []);

        Assert.Equal(CableReturnDecision.Play, VirtualCable.Decide(scan, new DefaultRenderIds(null, null, null)));
    }

    [Fact]
    public void Compara_o_identificador_sem_diferenciar_maiusculas()
    {
        var scan = VirtualCable.Scan([Ponto("{0.0.0.ABC}.{DEF}", CableInput.Name)], []);

        Assert.Equal(CableReturnDecision.RefusedLoop, VirtualCable.Decide(scan, new DefaultRenderIds(null, "{0.0.0.abc}.{def}", null)));
    }

    [Fact]
    public void O_Input_vira_padrao_durante_a_sessao_e_depois_deixa_de_ser()
    {
        var scan = VirtualCable.Scan([Alto, CableInput], []);

        Assert.Equal(CableReturnDecision.Play, VirtualCable.Decide(scan, new DefaultRenderIds("alto", "alto", "alto")));
        Assert.Equal(CableReturnDecision.RefusedLoop, VirtualCable.Decide(scan, new DefaultRenderIds("alto", "alto", "in")));
        Assert.Equal(CableReturnDecision.Play, VirtualCable.Decide(scan, new DefaultRenderIds("alto", "alto", "alto")));
    }

    // ---- D8: sem VB-Cable ----

    [Fact]
    public void Pagina_oficial_e_texto_de_uma_frase_sem_instalador()
    {
        Assert.Equal("https://vb-audio.com/Cable/", VirtualCable.OfficialPage);
        Assert.EndsWith(".", VirtualCable.MissingMessage);
        Assert.DoesNotContain('\n', VirtualCable.MissingMessage);
        Assert.DoesNotContain('—', VirtualCable.MissingMessage); // sem travessão (CLAUDE.md)
        Assert.EndsWith(".", VirtualCable.LoopMessage);
        Assert.DoesNotContain('\n', VirtualCable.LoopMessage);
    }

    [Theory]
    [InlineData(0u, EndpointKind.Unknown)] // rede
    [InlineData(1u, EndpointKind.Speakers)]
    [InlineData(2u, EndpointKind.Speakers)] // entrada de linha
    [InlineData(3u, EndpointKind.Headphones)]
    [InlineData(4u, EndpointKind.Microphone)]
    [InlineData(5u, EndpointKind.Headset)]
    [InlineData(9u, EndpointKind.Display)]
    [InlineData(10u, EndpointKind.Unknown)]
    [InlineData(99u, EndpointKind.Unknown)]
    public void Formato_fisico_do_Windows_vira_o_tipo_do_icone(uint formFactor, EndpointKind esperado) =>
        Assert.Equal(esperado, EndpointKinds.FromFormFactor(formFactor));

    [Theory]
    [InlineData("%windir%\\system32\\mmres.dll,-3010", EndpointKind.Speakers)]
    [InlineData("%windir%\\system32\\mmres.dll,-3011", EndpointKind.Headphones)]
    [InlineData("%windir%\\system32\\mmres.dll,-3015", EndpointKind.Headset)]
    [InlineData("%windir%\\system32\\MMRES.DLL,-3014", EndpointKind.Microphone)]
    [InlineData("%windir%\\system32\\mmres.dll,-3017", EndpointKind.Display)]
    [InlineData("%windir%\\system32\\mmres.dll,-3012", EndpointKind.Unknown)] // não conferido: o chamador cai no formato físico
    [InlineData("%windir%\\System32\\DriverStore\\x\\vbaudio_cable64_win10.sys,-100", EndpointKind.Unknown)]
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,6", EndpointKind.Headset)] // L80PRO no PC, 13/12/2026
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,10", EndpointKind.Speakers)] // Alto-falantes do PC
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,2", EndpointKind.Headphones)]
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,5", EndpointKind.Microphone)]
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,8", EndpointKind.Display)]
    [InlineData("C:\\WINDOWS\\system32\\mmres.dll,99", EndpointKind.Unknown)]
    [InlineData("mmres.dll,abc", EndpointKind.Unknown)]
    [InlineData("", EndpointKind.Unknown)]
    [InlineData(null, EndpointKind.Unknown)]
    public void Icone_do_Windows_vira_o_tipo_do_icone(string? caminho, EndpointKind esperado) =>
        Assert.Equal(esperado, EndpointKinds.FromIconPath(caminho));
}

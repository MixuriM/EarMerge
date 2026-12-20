using EarMerge.App.Tray;
using EarMerge.Core;

namespace EarMerge.Tests;

// Etapa 6, parte 4a: estado do ícone, texto do tooltip e itens do menu da bandeja (D1 a D4). Lógica pura: nenhum ícone real.
public class TrayStatusTests
{
    private static TrayStatus S(AppRole? role, TrayRunState run = TrayRunState.Stopped, int senders = 0, bool mic = false) => new(role, run, senders, mic);

    [Fact]
    public void Nenhuma_sessao_e_icone_inativo()
    {
        Assert.Equal(TrayIconState.Inactive, TrayText.IconState(S(AppRole.Sender)));
        Assert.Equal(TrayIconState.Inactive, TrayText.IconState(S(null)));
    }

    [Theory]
    [InlineData(AppRole.Sender)]
    [InlineData(AppRole.Receiver)]
    public void Sessao_rodando_e_icone_ativo(AppRole role) =>
        Assert.Equal(TrayIconState.Active, TrayText.IconState(S(role, TrayRunState.Running, 1)));

    [Theory]
    [InlineData(AppRole.Sender)]
    [InlineData(AppRole.Receiver)]
    public void Microfone_transmitindo_e_o_terceiro_icone(AppRole role) =>
        Assert.Equal(TrayIconState.Microphone, TrayText.IconState(S(role, TrayRunState.Running, 1, mic: true)));

    [Fact]
    public void Microfone_com_a_sessao_parada_nao_acende_o_ponto() =>
        Assert.Equal(TrayIconState.Inactive, TrayText.IconState(S(AppRole.Sender, TrayRunState.Stopped, mic: true)));

    [Fact]
    public void Erro_nao_e_um_quarto_icone_fica_inativo_e_vai_para_o_tooltip()
    {
        var erro = S(AppRole.Receiver, TrayRunState.Error);

        Assert.Equal(TrayIconState.Inactive, TrayText.IconState(erro));
        Assert.Contains("erro", TrayText.Tooltip(erro));
    }

    [Theory]
    [InlineData(AppRole.Sender, TrayRunState.Stopped, 0, false, "EarMerge - Emissor: parado")]
    [InlineData(AppRole.Receiver, TrayRunState.Running, 2, false, "EarMerge - Receptor: ativo, 2 emissores")]
    [InlineData(AppRole.Receiver, TrayRunState.Running, 1, false, "EarMerge - Receptor: ativo, 1 emissor")]
    [InlineData(AppRole.Receiver, TrayRunState.Running, 0, false, "EarMerge - Receptor: ativo, sem emissores")]
    [InlineData(AppRole.Receiver, TrayRunState.Running, 2, true, "EarMerge - Receptor: microfone transmitindo")]
    [InlineData(AppRole.Receiver, TrayRunState.Stopped, 0, false, "EarMerge - Receptor: parado")]
    [InlineData(AppRole.Sender, TrayRunState.Running, 0, false, "EarMerge - Emissor: enviando")]
    [InlineData(AppRole.Sender, TrayRunState.Running, 0, true, "EarMerge - Emissor: microfone transmitindo")]
    [InlineData(null, TrayRunState.Stopped, 0, false, "EarMerge: parado")]
    public void Tooltip_diz_papel_e_estado_nos_textos_do_mockup(AppRole? role, TrayRunState run, int senders, bool mic, string esperado) =>
        Assert.Equal(esperado, TrayText.Tooltip(S(role, run, senders, mic)));

    [Fact]
    public void Tooltip_cabe_no_limite_do_Windows_e_nao_tem_dado_pessoal()
    {
        foreach (var role in new AppRole?[] { null, AppRole.Sender, AppRole.Receiver })
            foreach (var run in Enum.GetValues<TrayRunState>())
            {
                var text = TrayText.Tooltip(S(role, run, 8, true));
                Assert.True(text.Length < TrayText.TooltipLimit, text);
                Assert.DoesNotContain(Environment.UserName, text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(Environment.MachineName, text, StringComparison.OrdinalIgnoreCase);
            }
    }

    [Fact]
    public void Menu_do_emissor_parado_tem_os_itens_do_mockup_na_ordem()
    {
        var itens = TrayMenu.Build(S(AppRole.Sender));

        Assert.Equal(new[] { "Abrir EarMerge", "Iniciar envio", "-", "Papel atual: Emissor", "-", "Sair" }, itens.Select(i => i.Separator ? "-" : i.Text));
        Assert.Equal(TrayCommand.Open, itens[0].Command);
        Assert.Equal(TrayCommand.StartStop, itens[1].Command);
        Assert.Equal(TrayCommand.Exit, itens[5].Command);
        Assert.All(itens.Where(i => i.Command is not null), i => Assert.True(i.Enabled));
    }

    [Fact]
    public void Papel_atual_e_so_informativo_sem_troca_por_ali()
    {
        var info = TrayMenu.Build(S(AppRole.Receiver)).Single(i => i.Text.StartsWith("Papel atual"));

        Assert.Null(info.Command);
        Assert.False(info.Enabled);
        Assert.Equal("Papel atual: Receptor", info.Text);
    }

    [Theory]
    [InlineData(AppRole.Sender, TrayRunState.Stopped, "Iniciar envio")]
    [InlineData(AppRole.Sender, TrayRunState.Running, "Parar envio")]
    [InlineData(AppRole.Receiver, TrayRunState.Stopped, "Iniciar recepção")]
    [InlineData(AppRole.Receiver, TrayRunState.Running, "Parar recepção")]
    [InlineData(AppRole.Receiver, TrayRunState.Error, "Iniciar recepção")]
    public void Iniciar_ou_parar_age_sobre_o_papel_atual(AppRole role, TrayRunState run, string texto) =>
        Assert.Equal(texto, TrayMenu.Build(S(role, run)).Single(i => i.Command == TrayCommand.StartStop).Text);

    [Fact]
    public void Sem_papel_na_Home_iniciar_ou_parar_fica_desabilitado()
    {
        var item = TrayMenu.Build(S(null)).Single(i => i.Command == TrayCommand.StartStop);

        Assert.False(item.Enabled);
        Assert.Equal("Iniciar ou parar", item.Text);
        Assert.Equal("Papel atual: nenhum", TrayMenu.Build(S(null)).Single(i => i.Text.StartsWith("Papel atual")).Text);
    }
}

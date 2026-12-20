using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

// Home (Etapa 6, parte 3c). Repositório e sessões falsos: nada abre áudio, mexe no mudo, inicia processo nem grava no %APPDATA%.
public sealed class HomeViewModelTests
{
    private sealed class Sessao(bool ativa) : IRoleSession
    {
        public bool IsActive { get; set; } = ativa;
        public bool Stop() { IsActive = false; return true; }
    }

    [Fact]
    public void Lancador_que_falha_vira_aviso_na_Home_e_um_link_bom_limpa_o_aviso()
    {
        var falha = true;
        var shell = new ShellViewModel(null, [], new Dictionary<AppRole, IRoleSession>(), _ => true);
        var home = new HomeViewModel(shell, new SettingsService(new FakeStore(), AppSettings.Defaults), () => null, () => false,
            _ => { if (falha) throw new System.ComponentModel.Win32Exception("sem navegador"); });

        home.OpenGitHubCommand.Execute(null);
        Assert.Contains(ProjectLinks.Repository, home.LinkError);

        falha = false;
        home.OpenGitHubCommand.Execute(null);
        Assert.Null(home.LinkError);
    }

    [Fact]
    public void Descricao_do_cartao_junta_estado_e_aviso_para_o_leitor_de_tela()
    {
        var rig = new Rig();
        rig.Receiver.IsActive = true;
        rig.Receiving = 2;
        rig.Home.Refresh();

        Assert.Equal("Recebendo: 2 emissores", rig.Home.ReceiveCardHelp);
        Assert.Equal(HomeViewModel.StopReceptionHint, rig.Home.SendCardHelp);

        rig.Receiver.IsActive = false;
        rig.Receiving = null;
        rig.Home.Refresh();

        Assert.Null(rig.Home.ReceiveCardHelp);
        Assert.Null(rig.Home.SendCardHelp);
    }

    [Fact]
    public void Site_barrado_pelo_filtro_avisa_em_vez_de_sumir()
    {
        var rig = new Rig(site: "http://exemplo.invalid");
        rig.Home.OpenSiteCommand.Execute(null);

        Assert.NotNull(rig.Home.LinkError);
        Assert.Empty(rig.Opened);
    }

    private sealed class Rig
    {
        public Sessao Sender = new(false), Receiver = new(false);
        public int? Receiving;
        public bool Sending, ReceiveFailed, SendFailed, MuteStuck;
        public readonly List<string> Opened = [];
        public readonly FakeStore Store = new();
        public SettingsService Settings;
        public ShellViewModel Shell;
        public HomeViewModel Home;

        public Rig(string? site = null, bool confirma = true)
        {
            Settings = new SettingsService(Store, AppSettings.Defaults);
            Shell = new ShellViewModel(null, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = Sender, [AppRole.Receiver] = Receiver }, _ => confirma);
            Home = new HomeViewModel(Shell, Settings, () => Receiving, () => Sending, Opened.Add, site, () => ReceiveFailed, () => SendFailed, () => MuteStuck);
        }
    }

    // Estado de erro e som mudo nos cartões (decisão do Marcos, 20/12/2026): antes apareciam como "parado".
    [Fact]
    public void Recepcao_que_terminou_em_erro_aparece_como_problema_no_cartao_Receber()
    {
        var rig = new Rig { ReceiveFailed = true };

        rig.Home.Refresh();

        Assert.Equal(HomeViewModel.ReceiveFailedText, rig.Home.ReceiveStateText);
        Assert.True(rig.Home.ReceiveStateIsProblem);
        Assert.Contains("A recepção não iniciou", rig.Home.ReceiveCardHelp);

        rig.ReceiveFailed = false;
        rig.Receiving = 1; // iniciou de novo: o erro some
        rig.Home.Refresh();
        Assert.Equal("Recebendo: 1 emissor", rig.Home.ReceiveStateText);
        Assert.False(rig.Home.ReceiveStateIsProblem);
    }

    [Fact]
    public void Envio_que_terminou_em_erro_ou_com_som_mudo_aparece_como_problema_no_cartao_Enviar()
    {
        var rig = new Rig { SendFailed = true };
        rig.Home.Refresh();
        Assert.Equal(HomeViewModel.SendFailedText, rig.Home.SendStateText);
        Assert.True(rig.Home.SendStateIsProblem);

        rig.SendFailed = false;
        rig.MuteStuck = true;
        rig.Home.Refresh();
        Assert.Equal(HomeViewModel.MuteStuckText, rig.Home.SendStateText);
        Assert.True(rig.Home.SendStateIsProblem);
        Assert.Contains("pode continuar mudo", rig.Home.SendCardHelp);

        rig.MuteStuck = false;
        rig.Home.Refresh();
        Assert.Null(rig.Home.SendStateText);
        Assert.False(rig.Home.SendStateIsProblem);
    }

    [Fact]
    public void Envio_rodando_vence_o_erro_antigo_e_nao_e_problema()
    {
        var rig = new Rig { SendFailed = true, MuteStuck = true, Sending = true };

        rig.Home.Refresh();

        Assert.Equal("Enviando áudio", rig.Home.SendStateText);
        Assert.False(rig.Home.SendStateIsProblem);
    }

    [Fact]
    public void Falha_ao_gravar_configuracoes_mostra_o_aviso_na_Home()
    {
        var rig = new Rig();
        Assert.Null(rig.Home.SettingsWarning);

        rig.Store.Fail = true;
        rig.Home.ShowOnStart = false; // a caixa da Home grava; a gravação falha
        rig.Home.Refresh();

        Assert.Equal(HomeViewModel.SettingsWarningText, rig.Home.SettingsWarning);
    }

    [Fact]
    public void Sem_sessao_os_dois_cartoes_ficam_sem_estado_nem_aviso()
    {
        var rig = new Rig();

        Assert.Null(rig.Home.SendStateText);
        Assert.Null(rig.Home.ReceiveStateText);
        Assert.Null(rig.Home.SendHintText);
        Assert.Null(rig.Home.ReceiveHintText);
    }

    [Theory]
    [InlineData(0, "Recebendo: nenhum emissor ainda")]
    [InlineData(1, "Recebendo: 1 emissor")]
    [InlineData(2, "Recebendo: 2 emissores")]
    public void Recepcao_ativa_cartao_Receber_mostra_so_o_estado_e_o_Enviar_avisa_que_encerra(int emissores, string texto)
    {
        var rig = new Rig();
        rig.Receiver.IsActive = true;
        rig.Receiving = emissores;

        rig.Home.Refresh();

        Assert.Equal(texto, rig.Home.ReceiveStateText);
        Assert.Null(rig.Home.SendStateText);
        Assert.Equal("Escolher aqui encerra a recepção (pede confirmação).", rig.Home.SendHintText);
        Assert.Null(rig.Home.ReceiveHintText);
    }

    [Fact]
    public void Envio_ativo_cartao_Enviar_mostra_Enviando_audio_e_o_Receber_avisa_que_encerra()
    {
        var rig = new Rig();
        rig.Sender.IsActive = true;
        rig.Sending = true;

        rig.Home.Refresh();

        Assert.Equal("Enviando áudio", rig.Home.SendStateText);
        Assert.Null(rig.Home.ReceiveStateText);
        Assert.Equal("Escolher aqui encerra o envio (pede confirmação).", rig.Home.ReceiveHintText);
        Assert.Null(rig.Home.SendHintText);
    }

    [Fact]
    public void Sessao_que_acaba_limpa_o_estado_na_proxima_atualizacao()
    {
        var rig = new Rig();
        rig.Receiver.IsActive = true;
        rig.Receiving = 3;
        rig.Home.Refresh();

        rig.Receiver.IsActive = false;
        rig.Receiving = null;
        rig.Home.Refresh();

        Assert.Null(rig.Home.ReceiveStateText);
        Assert.Null(rig.Home.SendHintText);
    }

    [Fact]
    public void Cartao_escolhe_o_papel_pelo_comando_do_shell()
    {
        var rig = new Rig();

        rig.Home.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(ShellPage.Receive, rig.Shell.Page);
    }

    [Fact]
    public void A_caixa_comeca_ligada_e_gravar_pela_caixa_atualiza_as_configuracoes()
    {
        var rig = new Rig();
        Assert.True(rig.Home.ShowOnStart);

        rig.Home.ShowOnStart = false;

        Assert.False(rig.Settings.Current.ShowHomeOnStart);
        Assert.False(rig.Store.Saved.Single().ShowHomeOnStart);
    }

    [Fact]
    public void Mudar_a_opcao_em_Configuracoes_reflete_na_caixa_sem_gravar_de_novo()
    {
        var rig = new Rig();

        rig.Settings.Update(s => s with { ShowHomeOnStart = false });

        Assert.False(rig.Home.ShowOnStart);
        Assert.Single(rig.Store.Saved); // a caixa não regrava o que acabou de receber
    }

    [Fact]
    public void Links_abrem_so_os_enderecos_https_conhecidos_pelo_lancador_injetado()
    {
        var rig = new Rig();

        rig.Home.OpenCablePageCommand.Execute(null);
        rig.Home.OpenGitHubCommand.Execute(null);
        rig.Home.OpenIssuesCommand.Execute(null);

        Assert.Equal([VirtualCable.OfficialPage, ProjectLinks.Repository, ProjectLinks.Issues], rig.Opened);
        Assert.All(rig.Opened, u => Assert.StartsWith("https://", u));
    }

    [Fact]
    public void Sem_endereco_do_site_o_botao_nao_existe_e_o_comando_nao_abre_nada()
    {
        var rig = new Rig(site: null);

        Assert.False(rig.Home.HasSite);
        rig.Home.OpenSiteCommand.Execute(null);

        Assert.Empty(rig.Opened);
    }

    [Fact]
    public void Com_endereco_https_do_site_o_botao_existe_e_abre()
    {
        var rig = new Rig(site: "https://exemplo.invalid/earmerge");

        Assert.True(rig.Home.HasSite);
        rig.Home.OpenSiteCommand.Execute(null);

        Assert.Equal(["https://exemplo.invalid/earmerge"], rig.Opened);
    }

    [Theory]
    [InlineData("http://exemplo.invalid")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-settings:privacy-microphone")]
    [InlineData("exemplo.invalid")]
    [InlineData("")]
    public void Endereco_do_site_que_nao_e_https_nunca_aparece_nem_abre(string site)
    {
        var rig = new Rig(site: site);

        Assert.False(rig.Home.HasSite);
        rig.Home.OpenSiteCommand.Execute(null);

        Assert.Empty(rig.Opened);
    }

    [Fact]
    public void Constantes_do_projeto_sao_https_e_o_site_ainda_nao_esta_definido()
    {
        Assert.True(ProjectLinks.IsOpenable(ProjectLinks.Repository));
        Assert.True(ProjectLinks.IsOpenable(ProjectLinks.Issues));
        Assert.True(ProjectLinks.IsOpenable(VirtualCable.OfficialPage));
        Assert.Null(ProjectLinks.Site);
    }
}

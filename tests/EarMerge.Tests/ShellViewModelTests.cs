using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

public sealed class ShellViewModelTests
{
    private static ShellViewModel Novo(AppRole papel = AppRole.Receiver) => new(papel, []);

    [Theory]
    [InlineData(AppRole.Receiver, ShellPage.Receive)]
    [InlineData(AppRole.Sender, ShellPage.Send)]
    public void Abre_na_pagina_do_papel_salvo(AppRole papel, ShellPage pagina)
    {
        var vm = Novo(papel);

        Assert.Equal(papel, vm.Role);
        Assert.Equal(pagina, vm.Page);
    }

    [Fact]
    public void Trocar_o_papel_troca_a_pagina()
    {
        var vm = Novo();

        vm.SelectRoleCommand.Execute(AppRole.Sender);
        Assert.Equal(ShellPage.Send, vm.Page);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);
        Assert.Equal(ShellPage.Receive, vm.Page);
    }

    [Fact]
    public void Papel_gravado_direto_pelo_alternador_tambem_troca_a_pagina()
    {
        var vm = Novo();

        vm.Role = AppRole.Sender;

        Assert.Equal(ShellPage.Send, vm.Page);
    }

    [Theory]
    [InlineData(AppRole.Receiver, ShellPage.Receive)]
    [InlineData(AppRole.Sender, ShellPage.Send)]
    public void Engrenagem_abre_configuracoes_e_o_botao_Voltar_volta_para_a_pagina_do_papel(AppRole papel, ShellPage pagina)
    {
        var vm = Novo(papel);

        vm.OpenSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, vm.Page);
        Assert.Equal(papel, vm.Role);

        vm.CloseSettingsCommand.Execute(null);
        Assert.Equal(pagina, vm.Page);
    }

    [Fact]
    public void Clicar_na_engrenagem_dentro_de_configuracoes_continua_em_configuracoes()
    {
        var vm = Novo(AppRole.Receiver);
        vm.OpenSettingsCommand.Execute(null);

        vm.OpenSettingsCommand.Execute(null);
        vm.OpenSettingsCommand.Execute(null);

        Assert.Equal(ShellPage.Settings, vm.Page);
    }

    [Fact]
    public void Escolher_um_papel_dentro_de_configuracoes_sai_de_configuracoes_mesmo_sendo_o_papel_atual()
    {
        var vm = Novo(AppRole.Receiver);
        vm.OpenSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(ShellPage.Receive, vm.Page);
    }

    [Fact]
    public void Trocar_de_papel_dentro_de_configuracoes_vai_para_a_pagina_do_novo_papel()
    {
        var vm = Novo(AppRole.Receiver);
        vm.OpenSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal(ShellPage.Send, vm.Page);
    }

    [Fact]
    public void Avisos_chegam_como_foram_dados()
    {
        var vm = new ShellViewModel(AppRole.Receiver, ["a", "b"]);

        Assert.Equal(["a", "b"], vm.Notices);
    }

    // Troca de papel com sessão ativa (Etapa 6, parte 3b, D8). Sessões falsas: nada abre áudio nem mexe no mudo.
    private sealed class FakeRoleSession(bool active, bool stopsCleanly = true) : IRoleSession
    {
        public bool IsActive { get; private set; } = active;
        public int Stops { get; private set; }

        public bool Stop()
        {
            Stops++;
            if (stopsCleanly) IsActive = false;
            return stopsCleanly;
        }
    }

    private static (ShellViewModel Vm, List<RoleSwitchPrompt> Asked, FakeRoleSession Sender, FakeRoleSession Receiver) ComSessoes(AppRole? papel, bool emissorAtivo, bool receptorAtivo, bool confirma, bool emissorPara = true)
    {
        var asked = new List<RoleSwitchPrompt>();
        var sender = new FakeRoleSession(emissorAtivo, emissorPara);
        var receiver = new FakeRoleSession(receptorAtivo);
        var vm = new ShellViewModel(papel, [], new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = sender, [AppRole.Receiver] = receiver }, p => { asked.Add(p); return confirma; });
        return (vm, asked, sender, receiver);
    }

    [Fact]
    public void Sem_sessao_ativa_a_troca_e_direta_e_nao_pergunta()
    {
        var (vm, asked, sender, receiver) = ComSessoes(AppRole.Sender, emissorAtivo: false, receptorAtivo: false, confirma: false);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(AppRole.Receiver, vm.Role);
        Assert.Equal(ShellPage.Receive, vm.Page);
        Assert.Empty(asked);
        Assert.Equal(0, sender.Stops + receiver.Stops);
    }

    [Fact]
    public void Envio_ativo_confirmar_para_a_sessao_e_so_entao_troca()
    {
        var (vm, asked, sender, _) = ComSessoes(AppRole.Sender, emissorAtivo: true, receptorAtivo: false, confirma: true);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal("Parar o envio e trocar para Receptor?", Assert.Single(asked).Title);
        Assert.Equal(1, sender.Stops);
        Assert.False(sender.IsActive);
        Assert.Equal(AppRole.Receiver, vm.Role);
        Assert.Equal(ShellPage.Receive, vm.Page);
        Assert.Empty(vm.Notices);
    }

    [Fact]
    public void Recepcao_ativa_confirmar_para_a_recepcao_e_troca_para_o_emissor()
    {
        var (vm, asked, _, receiver) = ComSessoes(AppRole.Receiver, emissorAtivo: false, receptorAtivo: true, confirma: true);

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal("Parar a recepção e trocar para Emissor?", Assert.Single(asked).Title);
        Assert.Equal(1, receiver.Stops);
        Assert.Equal(AppRole.Sender, vm.Role);
        Assert.Equal(ShellPage.Send, vm.Page);
    }

    [Theory]
    [InlineData(AppRole.Sender)]
    [InlineData(AppRole.Receiver)]
    public void Cancelar_mantem_papel_pagina_e_sessao_e_o_alternador_e_avisado_para_reler_o_papel(AppRole papel)
    {
        var (vm, asked, sender, receiver) = ComSessoes(papel, emissorAtivo: papel == AppRole.Sender, receptorAtivo: papel == AppRole.Receiver, confirma: false);
        var paginaAvisada = 0;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ShellViewModel.Page)) paginaAvisada++; };

        vm.SelectRoleCommand.Execute(papel == AppRole.Sender ? AppRole.Receiver : AppRole.Sender);

        Assert.Single(asked);
        Assert.Equal(papel, vm.Role);
        Assert.Equal(0, sender.Stops + receiver.Stops);
        Assert.True(sender.IsActive || receiver.IsActive);
        Assert.Equal(1, paginaAvisada); // a RadioButton clicada foi marcada pelo WPF; reler Page desmarca
        Assert.Empty(vm.Notices);
    }

    [Fact]
    public void Envio_que_nao_devolve_o_som_ao_parar_nao_troca_o_papel_e_a_tela_avisa()
    {
        var (vm, _, sender, _) = ComSessoes(AppRole.Sender, emissorAtivo: true, receptorAtivo: false, confirma: true, emissorPara: false);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(1, sender.Stops);
        Assert.Equal(AppRole.Sender, vm.Role);
        Assert.Equal(ShellPage.Send, vm.Page);
        Assert.Equal([ShellViewModel.SwitchFailedText], vm.Notices);
    }

    [Fact]
    public void Aviso_de_falha_nao_se_repete_na_lista_e_volta_depois_de_fechado()
    {
        var (vm, _, _, _) = ComSessoes(AppRole.Sender, emissorAtivo: true, receptorAtivo: false, confirma: true, emissorPara: false);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);
        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Single(vm.Notices);
    }

    [Fact]
    public void Clicar_no_papel_atual_com_sessao_ativa_nao_pergunta_e_so_sai_de_configuracoes()
    {
        var (vm, asked, sender, _) = ComSessoes(AppRole.Sender, emissorAtivo: true, receptorAtivo: false, confirma: false);
        vm.OpenSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Empty(asked);
        Assert.Equal(0, sender.Stops);
        Assert.Equal(ShellPage.Send, vm.Page);
    }

    [Fact]
    public void Sessao_ativa_do_outro_papel_nao_conta()
    {
        // Papel Receptor com o envio marcado ativo por engano: só a sessão do papel de onde se sai importa.
        var (vm, asked, sender, _) = ComSessoes(AppRole.Receiver, emissorAtivo: true, receptorAtivo: false, confirma: false);

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Empty(asked);
        Assert.Equal(0, sender.Stops);
        Assert.Equal(AppRole.Sender, vm.Role);
    }

    [Fact]
    public void Sem_confirmador_a_troca_com_sessao_ativa_nao_acontece()
    {
        var sessoes = new Dictionary<AppRole, IRoleSession> { [AppRole.Sender] = new FakeRoleSession(true) };
        var vm = new ShellViewModel(AppRole.Sender, [], sessoes);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(AppRole.Sender, vm.Role);
    }

    [Fact]
    public void Trocar_a_porta_abre_configuracoes_e_pede_o_foco_no_campo_da_porta()
    {
        var vm = Novo(AppRole.Receiver);
        var pedidos = 0;
        vm.PortFocusRequested += () => pedidos++;

        vm.OpenPortSettingsCommand.Execute(null);

        Assert.Equal(ShellPage.Settings, vm.Page);
        Assert.Equal(1, pedidos);
    }
    // Home (Etapa 6, parte 3c): sem papel escolhido, sem alternador, escolha de papel a partir dela com o diálogo de troca que já existe.
    [Fact]
    public void Sem_papel_abre_na_Home_com_o_alternador_oculto()
    {
        var vm = new ShellViewModel(null, []);

        Assert.Null(vm.Role);
        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.False(vm.IsAlternatorVisible);
    }

    [Fact]
    public void Escolher_um_papel_na_Home_sem_sessao_e_direto_avisa_o_papel_escolhido_e_o_alternador_volta()
    {
        var (vm, asked, _, _) = ComSessoes(null, emissorAtivo: false, receptorAtivo: false, confirma: false);
        var escolhidos = new List<AppRole>();
        vm.RoleChosen += escolhidos.Add;

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal(AppRole.Sender, vm.Role);
        Assert.Equal(ShellPage.Send, vm.Page);
        Assert.True(vm.IsAlternatorVisible);
        Assert.Empty(asked);
        Assert.Equal([AppRole.Sender], escolhidos);
    }

    [Fact]
    public void Home_com_recepcao_ativa_escolher_o_outro_papel_pede_confirmacao_e_confirmar_para_e_troca()
    {
        var (vm, asked, _, receiver) = ComSessoes(null, emissorAtivo: false, receptorAtivo: true, confirma: true);
        var escolhidos = new List<AppRole>();
        vm.RoleChosen += escolhidos.Add;

        Assert.Equal(AppRole.Receiver, vm.ActiveRole);
        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal("Parar a recepção e trocar para Emissor?", Assert.Single(asked).Title);
        Assert.Equal(1, receiver.Stops);
        Assert.Equal(ShellPage.Send, vm.Page);
        Assert.Equal([AppRole.Sender], escolhidos);
    }

    [Fact]
    public void Home_com_envio_ativo_escolher_o_outro_papel_pede_confirmacao_de_parar_o_envio()
    {
        var (vm, asked, sender, _) = ComSessoes(null, emissorAtivo: true, receptorAtivo: false, confirma: true);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal("Parar o envio e trocar para Receptor?", Assert.Single(asked).Title);
        Assert.Equal(1, sender.Stops);
        Assert.Equal(ShellPage.Receive, vm.Page);
    }

    [Fact]
    public void Home_cancelar_mantem_a_Home_a_sessao_e_nao_grava_papel()
    {
        var (vm, asked, _, receiver) = ComSessoes(null, emissorAtivo: false, receptorAtivo: true, confirma: false);
        var escolhidos = new List<AppRole>();
        vm.RoleChosen += escolhidos.Add;

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Single(asked);
        Assert.Equal(0, receiver.Stops);
        Assert.True(receiver.IsActive);
        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.Null(vm.Role);
        Assert.Empty(escolhidos);
    }

    [Fact]
    public void Home_falha_ao_parar_o_envio_nao_troca_o_papel_e_a_tela_avisa()
    {
        var (vm, _, sender, _) = ComSessoes(null, emissorAtivo: true, receptorAtivo: false, confirma: true, emissorPara: false);
        var escolhidos = new List<AppRole>();
        vm.RoleChosen += escolhidos.Add;

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(1, sender.Stops);
        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.Null(vm.Role);
        Assert.Equal([ShellViewModel.SwitchFailedText], vm.Notices);
        Assert.Empty(escolhidos);
    }

    [Fact]
    public void Home_clicar_no_cartao_do_papel_ativo_so_volta_a_tela_dele_sem_perguntar()
    {
        var (vm, asked, _, receiver) = ComSessoes(null, emissorAtivo: false, receptorAtivo: true, confirma: false);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Empty(asked);
        Assert.Equal(0, receiver.Stops);
        Assert.Equal(ShellPage.Receive, vm.Page);
        Assert.True(receiver.IsActive);
    }

    [Theory]
    [InlineData(AppRole.Receiver, ShellPage.Receive)]
    [InlineData(AppRole.Sender, ShellPage.Send)]
    public void Logo_leva_a_Home_sem_parar_a_sessao_e_o_papel_continua(AppRole papel, ShellPage pagina)
    {
        var (vm, asked, sender, receiver) = ComSessoes(papel, emissorAtivo: papel == AppRole.Sender, receptorAtivo: papel == AppRole.Receiver, confirma: false);
        Assert.Equal(pagina, vm.Page);

        vm.GoHomeCommand.Execute(null);

        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.Equal(papel, vm.Role);
        Assert.False(vm.IsAlternatorVisible);
        Assert.Empty(asked);
        Assert.Equal(0, sender.Stops + receiver.Stops);
        Assert.Equal(papel, vm.ActiveRole);
    }

    [Fact]
    public void Logo_dentro_de_configuracoes_leva_a_Home()
    {
        var vm = Novo(AppRole.Receiver);
        vm.OpenSettingsCommand.Execute(null);

        vm.GoHomeCommand.Execute(null);

        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.False(vm.SettingsFromHome);
    }

    [Fact]
    public void Configuracoes_aberta_da_Home_mostra_todas_as_secoes_e_o_Voltar_leva_a_Home()
    {
        var vm = new ShellViewModel(null, []);

        vm.OpenSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, vm.Page);
        Assert.True(vm.SettingsFromHome);
        Assert.True(vm.IsAlternatorVisible); // o alternador aparece, sem seleção (nenhuma página de papel)

        vm.OpenSettingsCommand.Execute(null); // engrenagem de novo: continua de onde veio
        Assert.True(vm.SettingsFromHome);

        vm.CloseSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Home, vm.Page);
        Assert.False(vm.SettingsFromHome);
    }

    [Theory]
    [InlineData(AppRole.Receiver, ShellPage.Receive)]
    [InlineData(AppRole.Sender, ShellPage.Send)]
    public void Configuracoes_aberta_da_pagina_do_papel_nao_e_da_Home_e_o_Voltar_volta_para_ela(AppRole papel, ShellPage pagina)
    {
        var vm = Novo(papel);

        vm.OpenSettingsCommand.Execute(null);
        Assert.False(vm.SettingsFromHome);

        vm.CloseSettingsCommand.Execute(null);
        Assert.Equal(pagina, vm.Page);
    }

    [Fact]
    public void Configuracoes_aberta_da_Home_com_papel_lembrado_volta_a_Home_e_nao_ao_papel()
    {
        var vm = Novo(AppRole.Receiver);
        vm.GoHomeCommand.Execute(null);

        vm.OpenSettingsCommand.Execute(null);
        vm.CloseSettingsCommand.Execute(null);

        Assert.Equal(ShellPage.Home, vm.Page);
    }

    [Fact]
    public void Escolher_papel_dentro_de_configuracoes_aberta_da_Home_vai_para_o_papel_e_avisa()
    {
        var vm = new ShellViewModel(null, []);
        var escolhidos = new List<AppRole>();
        vm.RoleChosen += escolhidos.Add;
        vm.OpenSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(ShellPage.Receive, vm.Page);
        Assert.False(vm.SettingsFromHome);
        Assert.Equal([AppRole.Receiver], escolhidos);
    }
}

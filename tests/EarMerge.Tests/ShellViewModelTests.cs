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

    private static (ShellViewModel Vm, List<RoleSwitchPrompt> Asked, FakeRoleSession Sender, FakeRoleSession Receiver) ComSessoes(AppRole papel, bool emissorAtivo, bool receptorAtivo, bool confirma, bool emissorPara = true)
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
}

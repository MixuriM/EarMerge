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
    public void Engrenagem_vai_a_configuracoes_e_volta_para_a_pagina_do_papel(AppRole papel, ShellPage pagina)
    {
        var vm = Novo(papel);

        vm.ToggleSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.Settings, vm.Page);
        Assert.Equal(papel, vm.Role);

        vm.ToggleSettingsCommand.Execute(null);
        Assert.Equal(pagina, vm.Page);
    }

    [Fact]
    public void Escolher_um_papel_dentro_de_configuracoes_sai_de_configuracoes_mesmo_sendo_o_papel_atual()
    {
        var vm = Novo(AppRole.Receiver);
        vm.ToggleSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Receiver);

        Assert.Equal(ShellPage.Receive, vm.Page);
    }

    [Fact]
    public void Trocar_de_papel_dentro_de_configuracoes_vai_para_a_pagina_do_novo_papel()
    {
        var vm = Novo(AppRole.Receiver);
        vm.ToggleSettingsCommand.Execute(null);

        vm.SelectRoleCommand.Execute(AppRole.Sender);

        Assert.Equal(ShellPage.Send, vm.Page);
    }

    [Fact]
    public void Avisos_chegam_como_foram_dados()
    {
        var vm = new ShellViewModel(AppRole.Receiver, ["a", "b"]);

        Assert.Equal(["a", "b"], vm.Notices);
    }
}

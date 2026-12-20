using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using EarMerge.App;
using EarMerge.App.Services;
using EarMerge.App.ViewModels;
using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>A janela de verdade (achados do G1, 20/12/2026), montada só com falsos: nenhum áudio, nenhum arquivo do usuário, nenhum processo.</summary>
[Collection("Interface")]
public class MainWindowTests
{
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }

    private static ButtonBase? Botao(DependencyObject root, string nome) =>
        Descendants<ButtonBase>(root).FirstOrDefault(b => b.IsVisible && UIElementAutomationPeer.CreatePeerForElement(b).GetName() == nome);

    private static void Invocar(ButtonBase botao)
    {
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(botao).GetPattern(PatternInterface.Invoke)!).Invoke();
        ReceiveScreen.Pump(200);
    }

    [Fact]
    public void Trocar_a_porta_na_janela_real_abre_Configuracoes()
    {
        using var ocupante = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp);
        ocupante.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0));
        using var screen = Ui.Run(() => new ReceiveScreen(port: ((System.Net.IPEndPoint)ocupante.LocalEndPoint!).Port));
        using var settings = Ui.Run(() => new SettingsRig(AppRole.Receiver));
        using var send = Ui.Run(() => new SendRig());
        Ui.Run(() =>
        {
            var home = new HomeViewModel(settings.Shell, settings.Settings, () => null, () => false, _ => { }, null);
            var window = new MainWindow(settings.Shell, home, screen.Vm, send.Vm, settings.Vm, new ThemeService());
            try
            {
                window.Show();
                ReceiveScreen.Pump(400);
                Assert.Equal(ShellPage.Receive, settings.Shell.Page);

                screen.Vm.ToggleReceptionCommand.Execute(null);
                screen.Refresh();
                ReceiveScreen.Pump(400);

                var botao = Botao(window, "Trocar a porta");
                Assert.True(botao is not null, "o botão Trocar a porta não apareceu");
                Invocar(botao!);
                Assert.Equal(ShellPage.Settings, settings.Shell.Page);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // Parte 4a: a janela de verdade, montada só com falsos (nenhum ícone de bandeja, áudio ou arquivo do usuário).
    private static T ComJanela<T>(Func<MainWindow, SettingsRig, T> teste)
    {
        using var screen = Ui.Run(() => new ReceiveScreen());
        using var settings = Ui.Run(() => new SettingsRig(AppRole.Receiver));
        using var send = Ui.Run(() => new SendRig());
        return Ui.Run(() =>
        {
            var home = new HomeViewModel(settings.Shell, settings.Settings, () => null, () => false, _ => { }, null);
            var window = new MainWindow(settings.Shell, home, screen.Vm, send.Vm, settings.Vm, new ThemeService());
            try
            {
                window.Show();
                ReceiveScreen.Pump(200);
                return teste(window, settings);
            }
            finally
            {
                window.CloseGuard = null;
                window.Close();
            }
        });
    }

    [Fact]
    public void Janela_escondida_na_bandeja_volta_com_BringToFront_visivel_e_ativa()
    {
        var voltou = ComJanela((window, _) =>
        {
            Assert.False(window.IsHiddenOrMinimized);
            window.Hide();
            Assert.True(window.IsHiddenOrMinimized);

            window.BringToFront(); // o mesmo caminho do ícone, do item Abrir e da segunda execução (D5)

            return window.IsVisible && !window.IsHiddenOrMinimized;
        });

        Assert.True(voltou);
    }

    [Fact]
    public void Janela_minimizada_conta_como_escondida_e_BringToFront_restaura()
    {
        ComJanela((window, _) =>
        {
            window.WindowState = WindowState.Minimized;
            Assert.True(window.IsHiddenOrMinimized);

            window.BringToFront();

            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.False(window.IsHiddenOrMinimized);
            return 0;
        });
    }

    [Fact]
    public void Fechar_com_a_guarda_que_esconde_nao_destroi_a_janela_e_ela_pode_voltar()
    {
        var escondeu = false;
        ComJanela((window, _) =>
        {
            window.CloseGuard = () =>
            {
                escondeu = true;
                window.Hide();
                return false;
            };

            window.Close();

            Assert.True(escondeu);
            Assert.False(window.IsVisible);
            window.BringToFront(); // seguiu viva: reabrir não lança
            Assert.True(window.IsVisible);
            return 0;
        });
    }

    [Fact]
    public void BringToFront_dentro_do_fechar_nao_lanca_porque_Show_nao_vale_com_a_janela_fechando()
    {
        var chamou = false;
        ComJanela((window, _) =>
        {
            window.CloseGuard = () =>
            {
                chamou = true;
                window.BringToFront(); // o diálogo de sair faz isto antes de perguntar
                return false;
            };

            window.Close();

            Assert.True(chamou);
            Assert.True(window.IsVisible);
            return 0;
        });
    }

    [Fact]
    public void Fechar_com_a_guarda_que_deixa_passar_fecha_de_verdade()
    {
        var fechou = false;
        ComJanela((window, _) =>
        {
            window.Closed += (_, _) => fechou = true;
            window.CloseGuard = () => true;

            window.Close();

            Assert.True(fechou);
            return 0;
        });
    }
}

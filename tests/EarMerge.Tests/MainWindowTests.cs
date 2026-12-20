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
            var window = new MainWindow(settings.Shell, home, screen.Vm, send.Vm, settings.Vm, settings.Sender.Session, new ThemeService());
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
}

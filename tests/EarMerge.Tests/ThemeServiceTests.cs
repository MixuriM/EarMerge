using System.Windows;
using System.Windows.Media;
using EarMerge.App.Services;
using EarMerge.Core;

namespace EarMerge.Tests;

/// <summary>Alternar Claro e Escuro com o app aberto (achado do Marcos, 16/12/2026): o botão principal e a engrenagem ficavam com o destaque do tema antigo.</summary>
[Collection("Interface")]
public class ThemeServiceTests
{
    [Fact]
    public void Botao_principal_segue_o_destaque_do_tema_depois_de_alternar_varias_vezes()
    {
        Ui.Run(() =>
        {
            var win = new Window();
            var service = new ThemeService();
            var botao = new Wpf.Ui.Controls.Button { Appearance = Wpf.Ui.Controls.ControlAppearance.Primary, Content = "x" };
            win.Content = botao;
            win.Show();
            try
            {
                foreach (var tema in new[] { AppTheme.Light, AppTheme.Dark, AppTheme.Light, AppTheme.Dark })
                {
                    service.Apply(tema, win);
                    ReceiveScreen.Pump(100);
                    botao.UpdateLayout();

                    var destaque = ((SolidColorBrush)Application.Current.FindResource("AccentFillColorDefaultBrush")).Color;
                    Assert.Equal(destaque, ((SolidColorBrush)botao.Background).Color);
                    Assert.Equal(destaque, ((SolidColorBrush)Application.Current.FindResource("AccentButtonBackground")).Color);
                }
            }
            finally
            {
                win.Close();
            }
        });
    }
}

using System.Windows;
using System.Windows.Media;
using EarMerge.App.Services;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace EarMerge.Tests;

/// <summary>
/// Alto contraste (R1m, 13/12/2026). O Windows de verdade não é ligado aqui: as paletas abaixo são valores inventados só para conferir que as cores do sistema chegam
/// às cores e pincéis do WPF UI (texto sobre o destaque, fundo da janela). Ver como as 4 paletas reais ficam é com o Marcos.
/// </summary>
[Collection("Interface")] // um Application só e o tema é global: as classes de tela não rodam em paralelo
public class HighContrastTests
{
    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    // Claro (estilo Deserto), escuro com destaque claro (estilo Aquáticos) e escuro com destaque roxo (estilo Céu noturno).
    private static readonly Dictionary<string, SystemPalette> Paletas = new()
    {
        ["claro"] = new(C("#FFFFFAEF"), C("#FF000000"), C("#FFFFFAEF"), C("#FF676767"), C("#FF903909"), C("#FFFFFFFF"), C("#FF0000FF")),
        ["escuro-ciano"] = new(C("#FF202020"), C("#FFFFFFFF"), C("#FF202020"), C("#FFA0A0A0"), C("#FF9BF1F7"), C("#FF000000"), C("#FF00FFFF")),
        ["escuro-roxo"] = new(C("#FF000000"), C("#FFFFFFFF"), C("#FF000000"), C("#FFC0C0C0"), C("#FFD7B4FF"), C("#FF000000"), C("#FFFFFF00")),
    };

    [Theory]
    [InlineData("claro")]
    [InlineData("escuro-ciano")]
    [InlineData("escuro-roxo")]
    public void Cores_do_sistema_chegam_aos_pinceis_do_WPF_UI(string nome)
    {
        var p = Paletas[nome];
        List<string> escritas = [];
        using var screen = Ui.Run(ReceivePageRenderTests.Ativo);
        try
        {
            Ui.Run(() =>
            {
                ApplicationThemeManager.Apply(p.IsDark ? ApplicationTheme.Dark : ApplicationTheme.Light, WindowBackdropType.None, updateAccent: false);
                escritas = HighContrastColors.Apply(Application.Current.Resources, p);
            });

            var dir = Environment.GetEnvironmentVariable("EARMERGE_RENDER_DIR");
            Ui.Run(() => ReceiveScreen.Render(screen, 900, dir is null ? null : Path.Combine(dir, $"receber-alto-contraste-{nome}-900.png")));

            Ui.Run(() =>
            {
                var r = Application.Current.Resources;
                Assert.Equal(p.HighlightText, ((SolidColorBrush)r["TextOnAccentFillColorPrimaryBrush"]).Color); // texto da aba Receptor e do Iniciar recepção
                Assert.Equal(p.Highlight, ((SolidColorBrush)r["AccentFillColorDefaultBrush"]).Color);
                Assert.Equal(p.Window, ((SolidColorBrush)r["ApplicationBackgroundBrush"]).Color);
                Assert.Equal(p.WindowText, ((SolidColorBrush)r["TextFillColorPrimaryBrush"]).Color);
            });
        }
        finally
        {
            Ui.Run(() =>
            {
                foreach (var key in escritas) Application.Current.Resources.Remove(key);
            });
            Ui.SetTheme(true);
        }
    }

    [Fact]
    public void Palette_marca_escuro_pela_cor_da_janela()
    {
        Assert.False(Paletas["claro"].IsDark);
        Assert.True(Paletas["escuro-ciano"].IsDark);
        Assert.True(Paletas["escuro-roxo"].IsDark);
    }
}

using System.Windows;
using System.Windows.Media;
using EarMerge.Core;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace EarMerge.App.Services;

/// <summary>
/// Tema escuro, claro ou automático (segue o Windows e reage à troca com o app aberto). Cada tema leva o destaque
/// turquesa e as cores de estado do projeto. Chamar só na thread da interface.
/// </summary>
public sealed class ThemeService
{
    // docs/etapa-5-resultados.md: destaque por tema.
    private static readonly Color DarkAccent = Color.FromRgb(0x2D, 0xD4, 0xBF);
    private static readonly Color LightAccent = Color.FromRgb(0x0F, 0x76, 0x6E);

    private readonly bool _windows11 = WindowsVersionCheck.IsWindows11(Environment.OSVersion.Version);

    private ResourceDictionary? _stateColors;
    private Window? _watched;
    private AppTheme _choice = AppTheme.Dark;
    private Window? _window;

    public ThemeService() => ApplicationThemeManager.Changed += (theme, _) => ApplyAccentAndStateColors(theme);

    // Windows 10: o FluentWindow cai no fundo sólido do tema. Alto contraste também fica sem Mica: com Mica o
    // FluentWindow monta o quadro de vidro e o Windows desenha a barra de título nativa junto com a do app (P8, F6).
    public WindowBackdropType Backdrop => _windows11 && !SystemParameters.HighContrast ? WindowBackdropType.Mica : WindowBackdropType.None;

    /// <summary>Refaz o tema atual, para o alto contraste ligado ou desligado com o app aberto.</summary>
    public void Reapply()
    {
        if (_window is not null) Apply(_choice, _window);
    }

    public void Apply(AppTheme choice, Window window)
    {
        _choice = choice;
        _window = window;
        if (_watched is not null) SystemThemeWatcher.UnWatch(_watched);
        _watched = null;

        // Alto contraste: o Windows manda nas cores, qualquer que seja a escolha (R1m: com "Escuro" o app ficava com a paleta normal).
        if (choice == AppTheme.Auto || SystemParameters.HighContrast)
        {
            ApplicationThemeManager.ApplySystemTheme(updateAccent: false);
            if (choice == AppTheme.Auto)
            {
                SystemThemeWatcher.Watch(window, Backdrop, updateAccents: false);
                _watched = window;
            }
        }
        else
        {
            ApplicationThemeManager.Apply(choice == AppTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark, Backdrop, updateAccent: false);
        }

        ApplyAccentAndStateColors(ApplicationThemeManager.GetAppTheme());
    }

    private void ApplyAccentAndStateColors(ApplicationTheme theme)
    {
        // Em alto contraste o Windows manda nas cores: não sobrescrever o destaque.
        if (theme != ApplicationTheme.HighContrast)
            ApplicationAccentColorManager.Apply(theme == ApplicationTheme.Light ? LightAccent : DarkAccent, theme);

        var merged = Application.Current.Resources.MergedDictionaries;
        if (_stateColors is not null) merged.Remove(_stateColors);
        var nome = theme == ApplicationTheme.Light ? "Light" : "Dark";
        _stateColors = new ResourceDictionary { Source = new Uri($"pack://application:,,,/EarMerge.App;component/Resources/StateColors.{nome}.xaml") };
        merged.Add(_stateColors);
    }
}

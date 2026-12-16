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
    private readonly List<string> _highContrastKeys = [];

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

        // O WPF UI monta botões e chaves (AccentButtonBackground e irmãs) com o destaque que está nos recursos no momento em que troca o tema.
        // Com o destaque do tema antigo ainda lá, o botão principal e a engrenagem ficavam com a cor do outro tema depois de alternar Claro e Escuro.
        // Por isso o destaque do tema de destino entra ANTES da troca.
        ApplyAccent(TargetTheme(choice));

        if (SystemParameters.HighContrast)
        {
            // Alto contraste (R1m): o Windows manda nas cores, qualquer que seja a escolha. A base é o Claro ou o Escuro conforme a cor da janela do sistema, e as cores base
            // são escritas por cima em ApplyAccentAndStateColors (ver HighContrastColors); os dicionários HC do WPF UI não são usados.
            ApplicationThemeManager.Apply(SystemPalette.Current.IsDark ? ApplicationTheme.Dark : ApplicationTheme.Light, Backdrop, updateAccent: false);
        }
        else if (choice == AppTheme.Auto)
        {
            ApplicationThemeManager.ApplySystemTheme(updateAccent: false);
            SystemThemeWatcher.Watch(window, Backdrop, updateAccents: false);
            _watched = window;
        }
        else
        {
            ApplicationThemeManager.Apply(choice == AppTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark, Backdrop, updateAccent: false);
        }

        ApplyAccentAndStateColors(ApplicationThemeManager.GetAppTheme());
    }

    // O tema que a escolha vai produzir (alto contraste segue a cor da janela do Windows; Automático segue o tema do Windows).
    private static ApplicationTheme TargetTheme(AppTheme choice) =>
        SystemParameters.HighContrast ? (SystemPalette.Current.IsDark ? ApplicationTheme.Dark : ApplicationTheme.Light)
        : choice == AppTheme.Auto ? (ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark)
        : choice == AppTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;

    private static void ApplyAccent(ApplicationTheme theme)
    {
        if (SystemParameters.HighContrast) ApplicationAccentColorManager.Apply(SystemPalette.Current.Highlight, theme);
        else ApplicationAccentColorManager.Apply(theme == ApplicationTheme.Light ? LightAccent : DarkAccent, theme);
    }

    private void ApplyAccentAndStateColors(ApplicationTheme theme)
    {
        var resources = Application.Current.Resources;
        foreach (var key in _highContrastKeys) resources.Remove(key);
        _highContrastKeys.Clear();

        ApplyAccent(theme);
        if (SystemParameters.HighContrast) _highContrastKeys.AddRange(HighContrastColors.Apply(resources, SystemPalette.Current));

        var merged = resources.MergedDictionaries;
        if (_stateColors is not null) merged.Remove(_stateColors);
        var nome = theme == ApplicationTheme.Light ? "Light" : "Dark";
        _stateColors = new ResourceDictionary { Source = new Uri($"pack://application:,,,/EarMerge.App;component/Resources/StateColors.{nome}.xaml") };
        merged.Add(_stateColors);
    }
}

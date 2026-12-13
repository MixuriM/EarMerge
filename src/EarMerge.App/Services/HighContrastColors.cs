using System.Windows;
using System.Windows.Media;

namespace EarMerge.App.Services;

/// <summary>As cores do sistema que o alto contraste do Windows define (ou valores de teste).</summary>
public readonly record struct SystemPalette(Color Window, Color WindowText, Color Control, Color GrayText, Color Highlight, Color HighlightText, Color HotTrack)
{
    public static SystemPalette Current => new(SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.ControlColor, SystemColors.GrayTextColor,
        SystemColors.HighlightColor, SystemColors.HighlightTextColor, SystemColors.HotTrackColor);

    /// <summary>Janela escura (luminância relativa abaixo da metade): escolhe o tema Escuro do WPF UI como base.</summary>
    public bool IsDark => (0.2126 * Window.R + 0.7152 * Window.G + 0.0722 * Window.B) < 128;
}

/// <summary>
/// Alto contraste (R1m, 13/12/2026): os dicionários HC1, HC2, HCBlack e HCWhite do WPF UI trazem cores fixas das 4 paletas padrão do Windows 11, então o texto sobre o
/// destaque (aba Receptor, "Iniciar recepção") e o fundo da janela saíam ilegíveis em Aquáticos, Céu noturno, Deserto e Entardecer. Em vez delas o app usa o tema Claro ou Escuro
/// como base e escreve por cima as cores base com as cores do sistema: o par Highlight e HighlightText, o par Window e WindowText e o GrayText são os que o Windows garante legíveis.
/// Os pincéis do WPF UI derivam dessas chaves de cor.
/// </summary>
public static class HighContrastColors
{
    public static IReadOnlyDictionary<string, Color> Map(SystemPalette p)
    {
        var map = new Dictionary<string, Color>();
        void Set(Color c, params string[] keys)
        {
            foreach (var k in keys) map[k] = c;
        }

        Set(p.Window, "ApplicationBackgroundColor", "SolidBackgroundFillColorBase", "SolidBackgroundFillColorBaseAlt", "SolidBackgroundFillColorSecondary", "SolidBackgroundFillColorTertiary",
            "SolidBackgroundFillColorQuarternary", "LayerFillColorDefault", "LayerFillColorAlt", "LayerOnMicaBaseAltFillColorDefault", "LayerOnMicaBaseAltFillColorSecondary",
            "LayerOnMicaBaseAltFillColorTertiary", "LayerOnAcrylicFillColorDefault", "AcrylicBackgroundFillColorDefault", "CardBackgroundFillColorDefault", "CardBackgroundFillColorSecondary",
            "ControlSolidFillColorDefault", "ControlAltFillColorSecondary", "ControlAltFillColorTertiary", "ControlAltFillColorQuarternary", "TextFillColorInverse", "FocusStrokeColorInner");
        Set(p.Control, "ControlFillColorDefault", "ControlFillColorSecondary", "ControlFillColorTertiary", "ControlFillColorInputActive", "ControlFillColorDisabled", "ControlAltFillColorDisabled",
            "SubtleFillColorSecondary", "SubtleFillColorTertiary", "AccentFillColorDisabled");
        Set(p.WindowText, "TextFillColorPrimary", "TextFillColorSecondary", "TextFillColorTertiary", "ControlStrokeColorDefault", "ControlStrokeColorSecondary", "ControlStrokeColorTertiary",
            "ControlStrongStrokeColorDefault", "ControlStrongFillColorDefault", "CardStrokeColorDefault", "CardStrokeColorDefaultSolid", "SurfaceStrokeColorDefault", "SurfaceStrokeColorFlyout",
            "DividerStrokeColorDefault", "FocusStrokeColorOuter", "KeyboardFocusBorderColor");
        Set(p.GrayText, "TextFillColorDisabled", "TextPlaceholderColor", "ControlStrongStrokeColorDisabled", "ControlStrongFillColorDisabled", "AccentTextFillColorDisabled", "TextOnAccentFillColorDisabled",
            "ControlStrokeColorOnAccentDisabled");
        Set(p.HighlightText, "TextOnAccentFillColorPrimary", "TextOnAccentFillColorSecondary", "TextOnAccentFillColorSelectedText", "ControlStrokeColorOnAccentDefault",
            "ControlStrokeColorOnAccentSecondary", "ControlStrokeColorOnAccentTertiary");
        Set(p.Highlight, "AccentFillColorDefault", "AccentFillColorSecondary", "AccentFillColorTertiary", "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2",
            "SystemAccentColorLight3", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3");
        Set(p.HotTrack, "AccentTextFillColorPrimary", "AccentTextFillColorSecondary", "AccentTextFillColorTertiary");
        return map;
    }

    /// <summary>
    /// Escreve as cores e os pincéis em <paramref name="target"/> e devolve as chaves escritas, para tirar depois. Os pincéis do WPF UI (e os de destaque que o
    /// ApplicationAccentColorManager escreve) têm cor fixa e não seguem a chave de cor, então cada pincel (<c>XxxBrush</c>) é reescrito junto.
    /// </summary>
    public static List<string> Apply(ResourceDictionary target, SystemPalette palette)
    {
        var written = new List<string>();
        foreach (var (key, color) in Map(palette))
        {
            target[key] = color;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var brushKey = key == "ApplicationBackgroundColor" ? "ApplicationBackgroundBrush" : key + "Brush";
            target[brushKey] = brush;
            written.Add(key);
            written.Add(brushKey);
        }

        return written;
    }
}

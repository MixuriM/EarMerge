using System.Windows;

namespace EarMerge.App.Controls;

/// <summary>Modo estreito (Etapa 6, parte 2b, D7): a página escreve <see cref="IsNarrowProperty"/> quando a largura útil passa abaixo de <see cref="NarrowBelow"/> e os modelos trocam o desenho.</summary>
public static class Layout
{
    /// <summary>Largura útil, em unidades do WPF, abaixo da qual a tela usa o modo estreito (decisão do Marcos, 11/12/2026).</summary>
    public const double NarrowBelow = 900;

    /// <summary>Largura útil abaixo da qual o selo do microfone no cartão vira "Transmitindo" (escolha do projeto, sem fonte: a 900 de largura a linha compacta inteira, com o selo longo, não cabe e cortaria o nome do emissor).</summary>
    public const double CompactBelow = 1000;

    public static readonly DependencyProperty IsCompactProperty =
        DependencyProperty.RegisterAttached("IsCompact", typeof(bool), typeof(Layout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsCompact(DependencyObject element) => (bool)element.GetValue(IsCompactProperty);

    public static void SetIsCompact(DependencyObject element, bool value) => element.SetValue(IsCompactProperty, value);

    public static readonly DependencyProperty IsNarrowProperty =
        DependencyProperty.RegisterAttached("IsNarrow", typeof(bool), typeof(Layout), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsNarrow(DependencyObject element) => (bool)element.GetValue(IsNarrowProperty);

    public static void SetIsNarrow(DependencyObject element, bool value) => element.SetValue(IsNarrowProperty, value);
}

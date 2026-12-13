using System.Windows;
using System.Windows.Controls;
using EarMerge.App.ViewModels;

namespace EarMerge.App.Controls;

/// <summary>Linha de estado com ícone e texto na cor do <see cref="StatusKind"/> (tela Enviar, parte 3a).</summary>
public partial class StatusLine : UserControl
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(StatusKind), typeof(StatusLine));
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(StatusLine), new PropertyMetadata(""));

    public StatusLine() => InitializeComponent();

    public StatusKind Kind
    {
        get => (StatusKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}

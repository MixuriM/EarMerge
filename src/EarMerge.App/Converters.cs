using System.Globalization;
using System.Windows;
using System.Windows.Data;
using EarMerge.App.Controls;
using EarMerge.App.ViewModels;

namespace EarMerge.App;

/// <summary>Texto nulo ou vazio some (Collapsed); com texto aparece. Só um sentido.</summary>
public sealed class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null or "" ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary><c>true</c> aparece e <c>false</c> some; com <see cref="Invert"/> é o contrário.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true != Invert ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Aviso de lista (silêncio ou sem sinal) para a gravidade da faixa: silêncio é informação, sem sinal é aviso.</summary>
public sealed class NoticeKindToSeverityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NoticeKind.NoSignal ? NoticeSeverity.Warning : NoticeSeverity.Info;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Ícone do botão de mudo: microfone cortado quando o botão oferece "Silenciar", microfone normal quando oferece "Reativar".</summary>
public sealed class MuteLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? "Reativar" : "Silenciar";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class MuteIconConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Wpf.Ui.Controls.SymbolRegular.Mic24 : Wpf.Ui.Controls.SymbolRegular.MicOff24;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

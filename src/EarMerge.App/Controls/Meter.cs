using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace EarMerge.App.Controls;

/// <summary>Marca de pico do medidor de nível (Etapa 6, parte 2b, D4): valor de 0 a 1 guardado no <c>ProgressBar</c>, que o modelo do estilo <c>LevelMeter</c> desenha como uma barra fina.</summary>
public static class Meter
{
    public static readonly DependencyProperty PeakProperty = DependencyProperty.RegisterAttached("Peak", typeof(double), typeof(Meter), new FrameworkPropertyMetadata(0.0));

    public static double GetPeak(DependencyObject element) => (double)element.GetValue(PeakProperty);

    public static void SetPeak(DependencyObject element, double value) => element.SetValue(PeakProperty, value);
}

/// <summary>Posição da marca de pico: margem esquerda = pico × (largura da trilha − largura da marca). Valor fora de 0 a 1 ou largura inválida não quebram o desenho.</summary>
public sealed class MeterPeakMarginConverter : IMultiValueConverter
{
    private const double MarkWidth = 2;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is not [double peak, double width] || double.IsNaN(peak) || double.IsNaN(width)) return new Thickness(0);
        var room = Math.Max(width - MarkWidth, 0);
        return new Thickness(Math.Clamp(peak, 0, 1) * room, 0, 0, 0);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

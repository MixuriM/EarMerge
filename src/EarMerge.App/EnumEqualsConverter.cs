using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace EarMerge.App;

/// <summary>
/// Compara o valor de um enum com o nome em <c>ConverterParameter</c>. Devolve <see cref="Visibility"/> se o destino for
/// Visibility, senão bool. Na volta, só <c>true</c> escreve (um RadioButton marcado grava o seu valor).
/// </summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var igual = string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);
        return targetType == typeof(Visibility) ? (igual ? Visibility.Visible : Visibility.Collapsed) : igual;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && parameter is string nome ? Enum.Parse(targetType, nome) : Binding.DoNothing;
}

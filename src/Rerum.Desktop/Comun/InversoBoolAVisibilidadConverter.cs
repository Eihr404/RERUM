using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Rerum.Desktop.Comun;

/// <summary>Convierte un valor booleano invertido en <see cref="Visibility"/>.</summary>
public sealed class InversoBoolAVisibilidadConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && b ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v != Visibility.Visible;
}

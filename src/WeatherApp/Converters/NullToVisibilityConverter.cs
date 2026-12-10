using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WeatherApp.Converters;

/// <summary>Collapses an element whose bound value is null or an empty string, such as an absent message.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null or "" ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

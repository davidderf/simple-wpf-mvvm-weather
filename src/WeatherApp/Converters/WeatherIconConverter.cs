using System.Globalization;
using System.Windows.Data;

using WeatherApp.Core.Models;

namespace WeatherApp.Converters;

/// <summary>
/// Picks the Segoe UI Symbol character for a <see cref="WeatherCondition"/> (design §7.3).
/// Bind the condition first and, optionally, <c>IsDay</c> second; without it the day symbol is used.
/// </summary>
public sealed class WeatherIconConverter : IMultiValueConverter
{
    private static readonly Dictionary<WeatherCondition, (string Day, string Night)> Icons = new()
    {
        [WeatherCondition.Clear] = ("☀", "\U0001F319"),               // sun, crescent moon
        [WeatherCondition.PartlyCloudy] = ("⛅", "☁"),            // sun behind cloud, cloud
        [WeatherCondition.Cloudy] = ("☁", "☁"),                  // cloud
        [WeatherCondition.Fog] = ("\U0001F32B", "\U0001F32B"),             // fog
        [WeatherCondition.Rain] = ("\U0001F327", "\U0001F327"),            // cloud with rain
        [WeatherCondition.Showers] = ("\U0001F326", "\U0001F327"),         // sun behind rain cloud, cloud with rain
        [WeatherCondition.Snow] = ("\U0001F328", "\U0001F328"),            // cloud with snow
        [WeatherCondition.Thunderstorm] = ("⛈", "⛈"),            // thunder cloud and rain
    };

    private const string UnknownIcon = "❓"; // question mark

    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length == 0 || values[0] is not WeatherCondition condition || !Icons.TryGetValue(condition, out var icon))
        {
            return UnknownIcon;
        }

        var isNight = values.Length > 1 && values[1] is false;
        return isNight ? icon.Night : icon.Day;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

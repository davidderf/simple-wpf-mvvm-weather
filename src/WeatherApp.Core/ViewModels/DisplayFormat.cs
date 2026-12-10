using System.Globalization;
using WeatherApp.Core.Models;

namespace WeatherApp.Core.ViewModels;

/// <summary>Number formatting shared by the display ViewModels.</summary>
internal static class DisplayFormat
{
    /// <summary>
    /// Rounds half away from zero (24.5 → "25"), and never shows "-0" for small negative values.
    /// </summary>
    public static string WholeNumber(double value)
    {
        var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        // Math.Round(-0.3) is -0, which would print as "-0"; adding 0.0 turns it into +0.
        return (rounded + 0.0).ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>For example "54°".</summary>
    public static string Degrees(double celsius, Units units) =>
        WholeNumber(UnitConverter.Temperature(celsius, units)) + "°";

    /// <summary>For example "54°F" or "12°C".</summary>
    public static string DegreesWithUnit(double celsius, Units units) =>
        Degrees(celsius, units) + (units == Units.Imperial ? "F" : "C");

    /// <summary>For example "9 mph" or "14 km/h".</summary>
    public static string Speed(double kilometersPerHour, Units units) =>
        WholeNumber(UnitConverter.WindSpeed(kilometersPerHour, units)) + (units == Units.Imperial ? " mph" : " km/h");

    /// <summary>For example "80%".</summary>
    public static string Percent(int value) => value.ToString(CultureInfo.InvariantCulture) + "%";
}

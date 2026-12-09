namespace WeatherApp.Core.Models;

/// <summary>Converts metric values for display (design D6).</summary>
public static class UnitConverter
{
    private const double KilometersPerMile = 1.609344;

    public static double Temperature(double celsius, Units units) =>
        units == Units.Imperial ? celsius * 9 / 5 + 32 : celsius;

    public static double WindSpeed(double kilometersPerHour, Units units) =>
        units == Units.Imperial ? kilometersPerHour / KilometersPerMile : kilometersPerHour;
}

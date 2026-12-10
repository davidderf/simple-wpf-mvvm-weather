using WeatherApp.Core.Models;

namespace WeatherApp.Core.ViewModels;

/// <summary>Current conditions as display text, in the selected units (design §4.4, D6).</summary>
public sealed class CurrentConditionsViewModel(CurrentWeather currentWeather, Units units)
{
    /// <summary>For example "54°F" or "12°C".</summary>
    public string Temperature { get; } = DisplayFormat.DegreesWithUnit(currentWeather.Temperature, units);

    /// <summary>For example "50°".</summary>
    public string FeelsLike { get; } = DisplayFormat.Degrees(currentWeather.FeelsLike, units);

    /// <summary>For example "81%".</summary>
    public string Humidity { get; } = DisplayFormat.Percent(currentWeather.Humidity);

    /// <summary>For example "9 mph" or "14 km/h".</summary>
    public string WindSpeed { get; } = DisplayFormat.Speed(currentWeather.WindSpeed, units);

    public string Description { get; } = currentWeather.Description;

    public WeatherCondition Condition { get; } = currentWeather.Condition;

    public bool IsDay { get; } = currentWeather.IsDay;
}

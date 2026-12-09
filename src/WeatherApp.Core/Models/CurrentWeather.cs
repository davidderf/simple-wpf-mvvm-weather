namespace WeatherApp.Core.Models;

/// <summary>Current conditions, in metric units (°C, km/h).</summary>
public sealed record CurrentWeather(
    double Temperature,
    double FeelsLike,
    int Humidity,
    double WindSpeed,
    WeatherCondition Condition,
    string Description,
    bool IsDay,
    DateTimeOffset ObservedAt);

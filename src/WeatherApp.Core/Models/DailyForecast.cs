namespace WeatherApp.Core.Models;

/// <summary>One forecast day, in metric units (°C).</summary>
public sealed record DailyForecast(
    DateOnly Date,
    double High,
    double Low,
    int? PrecipitationChance,
    WeatherCondition Condition);

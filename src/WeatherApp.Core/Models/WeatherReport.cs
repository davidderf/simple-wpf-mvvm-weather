namespace WeatherApp.Core.Models;

/// <summary>Current conditions and the daily forecast for a location. Always metric (design D6).</summary>
public sealed record WeatherReport(Location Location, CurrentWeather Current, IReadOnlyList<DailyForecast> Daily);

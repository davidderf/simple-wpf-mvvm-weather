namespace WeatherApp.Core.Models;

/// <summary>A place found by the city search.</summary>
public sealed record Location(string Name, string? Region, string? Country, double Latitude, double Longitude);

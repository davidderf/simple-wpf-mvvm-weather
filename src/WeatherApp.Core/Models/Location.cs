using System.Text.Json.Serialization;

namespace WeatherApp.Core.Models;

/// <summary>A place found by the city search.</summary>
public sealed record Location(string Name, string? Region, string? Country, double Latitude, double Longitude)
{
    /// <summary>For example "Seattle, Washington, United States", leaving out missing parts.</summary>
    [JsonIgnore]
    public string FullName => JoinPresent(Name, Region, Country)!;

    /// <summary>For example "Washington, United States", leaving out missing parts; null when both are missing.</summary>
    [JsonIgnore]
    public string? RegionAndCountry => JoinPresent(Region, Country);

    private static string? JoinPresent(params string?[] parts)
    {
        var joined = string.Join(", ", parts.Where(part => !string.IsNullOrEmpty(part)));
        return joined.Length > 0 ? joined : null;
    }
}

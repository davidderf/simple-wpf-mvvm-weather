namespace WeatherApp.Core.Models;

/// <summary>Display units. Data is always stored in metric (design D6).</summary>
public enum Units
{
    /// <summary>°C and km/h.</summary>
    Metric,

    /// <summary>°F and mph.</summary>
    Imperial,
}

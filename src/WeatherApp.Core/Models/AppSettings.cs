namespace WeatherApp.Core.Models;

/// <summary>What the app remembers between runs (design §6).</summary>
public sealed record AppSettings(Location? LastLocation, Units Units)
{
    /// <summary>
    /// Used on first run, or when the settings file is missing or unreadable. Imperial, since the app is
    /// written for a US audience.
    /// </summary>
    public static AppSettings Default { get; } = new(LastLocation: null, Units.Imperial);
}

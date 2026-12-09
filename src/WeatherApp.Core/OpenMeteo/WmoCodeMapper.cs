using WeatherApp.Core.Models;

namespace WeatherApp.Core.OpenMeteo;

/// <summary>Maps Open-Meteo's WMO weather codes to a condition and a description.</summary>
public static class WmoCodeMapper
{
    public static (WeatherCondition Condition, string Description) Map(int code) => code switch
    {
        0 => (WeatherCondition.Clear, "Clear sky"),
        1 => (WeatherCondition.PartlyCloudy, "Mainly clear"),
        2 => (WeatherCondition.PartlyCloudy, "Partly cloudy"),
        3 => (WeatherCondition.Cloudy, "Overcast"),
        45 => (WeatherCondition.Fog, "Fog"),
        48 => (WeatherCondition.Fog, "Freezing fog"),
        51 => (WeatherCondition.Rain, "Light drizzle"),
        53 => (WeatherCondition.Rain, "Moderate drizzle"),
        55 => (WeatherCondition.Rain, "Dense drizzle"),
        56 => (WeatherCondition.Rain, "Light freezing drizzle"),
        57 => (WeatherCondition.Rain, "Dense freezing drizzle"),
        61 => (WeatherCondition.Rain, "Slight rain"),
        63 => (WeatherCondition.Rain, "Moderate rain"),
        65 => (WeatherCondition.Rain, "Heavy rain"),
        66 => (WeatherCondition.Rain, "Light freezing rain"),
        67 => (WeatherCondition.Rain, "Heavy freezing rain"),
        71 => (WeatherCondition.Snow, "Slight snowfall"),
        73 => (WeatherCondition.Snow, "Moderate snowfall"),
        75 => (WeatherCondition.Snow, "Heavy snowfall"),
        77 => (WeatherCondition.Snow, "Snow grains"),
        80 => (WeatherCondition.Showers, "Slight rain showers"),
        81 => (WeatherCondition.Showers, "Moderate rain showers"),
        82 => (WeatherCondition.Showers, "Violent rain showers"),
        85 => (WeatherCondition.Snow, "Slight snow showers"),
        86 => (WeatherCondition.Snow, "Heavy snow showers"),
        95 => (WeatherCondition.Thunderstorm, "Thunderstorm"),
        96 => (WeatherCondition.Thunderstorm, "Thunderstorm with slight hail"),
        99 => (WeatherCondition.Thunderstorm, "Thunderstorm with heavy hail"),
        _ => (WeatherCondition.Unknown, "Unknown"),
    };
}

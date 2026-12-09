using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WeatherApp.Core.Models;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.OpenMeteo;

/// <summary>Current conditions and forecast through the Open-Meteo forecast API (design §5.2).</summary>
public sealed class OpenMeteoWeatherClient(HttpClient http) : IWeatherService
{
    private const string CurrentWeatherFields =
        "temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,is_day";

    private const string DailyForecastFields =
        "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max";

    public async Task<WeatherReport> GetReportAsync(Location location, CancellationToken ct)
    {
        // No unit parameters: the API's defaults are °C and km/h, and conversion is local (design D6).
        // Invariant culture, so coordinates are written as 47.6 and never 47,6.
        var url = string.Create(CultureInfo.InvariantCulture,
            $"v1/forecast?latitude={location.Latitude}&longitude={location.Longitude}" +
            $"&current={CurrentWeatherFields}&daily={DailyForecastFields}&timezone=auto&forecast_days=7");

        return await OpenMeteoHttp.GetAsync<ForecastResponse, WeatherReport>(
                http, url, response => Map(location, response), ct)
            .ConfigureAwait(false);
    }

    private static WeatherReport Map(Location location, ForecastResponse response)
    {
        var currentWeather = response.CurrentWeather;
        var (condition, description) = WmoCodeMapper.Map(currentWeather.WeatherCode);

        // Times are local to the location; utc_offset_seconds gives the offset.
        var observedAt = new DateTimeOffset(
            DateTime.Parse(currentWeather.Time, CultureInfo.InvariantCulture),
            TimeSpan.FromSeconds(response.UtcOffsetSeconds));

        return new WeatherReport(
            location,
            new CurrentWeather(
                currentWeather.Temperature,
                currentWeather.FeelsLike,
                currentWeather.Humidity,
                currentWeather.WindSpeed,
                condition,
                description,
                IsDay: currentWeather.IsDay == 1,
                observedAt),
            MapDaily(response.DailyForecast));
    }

    // The API returns one array per field; day i is element i of each array.
    private static IReadOnlyList<DailyForecast> MapDaily(DailyForecastBlock dailyForecast)
    {
        var days = dailyForecast.Time.Count;
        if (dailyForecast.WeatherCode.Count != days || dailyForecast.High.Count != days ||
            dailyForecast.Low.Count != days || dailyForecast.PrecipitationChance.Count != days)
        {
            throw new JsonException("The daily arrays have different lengths.");
        }

        return [.. Enumerable.Range(0, days).Select(i => new DailyForecast(
            DateOnly.Parse(dailyForecast.Time[i], CultureInfo.InvariantCulture),
            dailyForecast.High[i],
            dailyForecast.Low[i],
            dailyForecast.PrecipitationChance[i],
            WmoCodeMapper.Map(dailyForecast.WeatherCode[i]).Condition))];
    }

    private sealed record ForecastResponse(
        [property: JsonPropertyName("utc_offset_seconds")] int UtcOffsetSeconds,
        [property: JsonPropertyName("current")] CurrentWeatherBlock CurrentWeather,
        [property: JsonPropertyName("daily")] DailyForecastBlock DailyForecast);

    private sealed record CurrentWeatherBlock(
        string Time,
        [property: JsonPropertyName("temperature_2m")] double Temperature,
        [property: JsonPropertyName("apparent_temperature")] double FeelsLike,
        [property: JsonPropertyName("relative_humidity_2m")] int Humidity,
        [property: JsonPropertyName("weather_code")] int WeatherCode,
        [property: JsonPropertyName("wind_speed_10m")] double WindSpeed,
        [property: JsonPropertyName("is_day")] int IsDay);

    private sealed record DailyForecastBlock(
        IReadOnlyList<string> Time,
        [property: JsonPropertyName("weather_code")] IReadOnlyList<int> WeatherCode,
        [property: JsonPropertyName("temperature_2m_max")] IReadOnlyList<double> High,
        [property: JsonPropertyName("temperature_2m_min")] IReadOnlyList<double> Low,
        [property: JsonPropertyName("precipitation_probability_max")] IReadOnlyList<int?> PrecipitationChance);
}

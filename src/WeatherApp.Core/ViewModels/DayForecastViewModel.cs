using System.Globalization;
using WeatherApp.Core.Models;

namespace WeatherApp.Core.ViewModels;

/// <summary>One forecast card as display text, in the selected units (design §4.4, D6).</summary>
/// <param name="today">The location's current date, so that day can be labeled "Today".</param>
public sealed class DayForecastViewModel(DailyForecast dailyForecast, Units units, DateOnly today)
{
    /// <summary>"Today", or a short day name such as "Thu".</summary>
    public string DayName { get; } = dailyForecast.Date == today
        ? "Today"
        : dailyForecast.Date.ToString("ddd", CultureInfo.InvariantCulture);

    /// <summary>For example "55°".</summary>
    public string High { get; } = DisplayFormat.Degrees(dailyForecast.High, units);

    /// <summary>For example "46°".</summary>
    public string Low { get; } = DisplayFormat.Degrees(dailyForecast.Low, units);

    /// <summary>For example "80%"; null when the forecast has no chance of rain for the day.</summary>
    public string? PrecipitationChance { get; } =
        dailyForecast.PrecipitationChance is { } chance ? DisplayFormat.Percent(chance) : null;

    public WeatherCondition Condition { get; } = dailyForecast.Condition;
}

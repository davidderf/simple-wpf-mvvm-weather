using WeatherApp.Core.Models;
using WeatherApp.Core.ViewModels;

namespace WeatherApp.Core.Tests.ViewModels;

public class DayForecastViewModelTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 9);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    // The first day of the captured Seattle forecast, in metric.
    private static readonly DailyForecast Day = new(Wednesday, High: 12.3, Low: 7.8, PrecipitationChance: 83, WeatherCondition.Rain);

    [Fact]
    public void Metric_ShowsHighAndLowInCelsius()
    {
        var viewModel = new DayForecastViewModel(Day, Units.Metric, today: Wednesday);

        Assert.Equal("12°", viewModel.High);
        Assert.Equal("8°", viewModel.Low);
    }

    [Fact]
    public void Imperial_ShowsHighAndLowInFahrenheit()
    {
        var viewModel = new DayForecastViewModel(Day, Units.Imperial, today: Wednesday);

        Assert.Equal("54°", viewModel.High); // 54.14
        Assert.Equal("46°", viewModel.Low);  // 46.04
    }

    [Fact]
    public void TheLocationsCurrentDate_IsCalledToday()
    {
        Assert.Equal("Today", new DayForecastViewModel(Day, Units.Imperial, today: Wednesday).DayName);
    }

    [Fact]
    public void OtherDates_ShowAShortDayName()
    {
        Assert.Equal("Wed", new DayForecastViewModel(Day, Units.Imperial, today: Thursday.AddDays(-2)).DayName);
        Assert.Equal("Thu", new DayForecastViewModel(Day with { Date = Thursday }, Units.Imperial, today: Wednesday).DayName);
    }

    [Fact]
    public void ShowsChanceOfRainAndCondition()
    {
        var viewModel = new DayForecastViewModel(Day, Units.Imperial, today: Wednesday);

        Assert.Equal("83%", viewModel.PrecipitationChance);
        Assert.Equal(WeatherCondition.Rain, viewModel.Condition);
    }

    [Fact]
    public void MissingChanceOfRain_ShowsNothing()
    {
        var viewModel = new DayForecastViewModel(Day with { PrecipitationChance = null }, Units.Imperial, today: Wednesday);

        Assert.Null(viewModel.PrecipitationChance);
    }
}

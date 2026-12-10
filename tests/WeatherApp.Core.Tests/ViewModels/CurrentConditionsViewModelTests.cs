using WeatherApp.Core.Models;
using WeatherApp.Core.ViewModels;

namespace WeatherApp.Core.Tests.ViewModels;

public class CurrentConditionsViewModelTests
{
    // The current conditions from the captured Seattle forecast, in metric as the API sends them.
    private static readonly CurrentWeather SeattleNow = new(
        Temperature: 11.7, FeelsLike: 8.3, Humidity: 92, WindSpeed: 24.5,
        WeatherCondition.Rain, "Light drizzle", IsDay: true,
        new DateTimeOffset(2026, 12, 9, 14, 45, 0, TimeSpan.FromHours(-8)));

    [Fact]
    public void Metric_ShowsCelsiusAndKilometersPerHour()
    {
        var viewModel = new CurrentConditionsViewModel(SeattleNow, Units.Metric);

        Assert.Equal("12°C", viewModel.Temperature);
        Assert.Equal("8°", viewModel.FeelsLike);
        Assert.Equal("25 km/h", viewModel.WindSpeed); // 24.5 rounds half away from zero
    }

    [Fact]
    public void Imperial_ShowsFahrenheitAndMilesPerHour()
    {
        var viewModel = new CurrentConditionsViewModel(SeattleNow, Units.Imperial);

        Assert.Equal("53°F", viewModel.Temperature); // 53.06
        Assert.Equal("47°", viewModel.FeelsLike);    // 46.94
        Assert.Equal("15 mph", viewModel.WindSpeed); // 15.22
    }

    [Fact]
    public void ShowsHumidityDescriptionConditionAndDaylight()
    {
        var viewModel = new CurrentConditionsViewModel(SeattleNow, Units.Imperial);

        Assert.Equal("92%", viewModel.Humidity);
        Assert.Equal("Light drizzle", viewModel.Description);
        Assert.Equal(WeatherCondition.Rain, viewModel.Condition);
        Assert.True(viewModel.IsDay);
    }

    [Fact]
    public void TemperatureJustBelowZero_ShowsZeroWithoutAMinusSign()
    {
        var viewModel = new CurrentConditionsViewModel(SeattleNow with { Temperature = -0.3 }, Units.Metric);

        Assert.Equal("0°C", viewModel.Temperature);
    }

    [Fact]
    public void NegativeTemperature_KeepsItsMinusSign()
    {
        var viewModel = new CurrentConditionsViewModel(SeattleNow with { Temperature = -5.6 }, Units.Metric);

        Assert.Equal("-6°C", viewModel.Temperature);
    }
}

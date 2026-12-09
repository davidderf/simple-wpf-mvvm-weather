using WeatherApp.Core.Models;

namespace WeatherApp.Core.Tests.Models;

public class UnitConverterTests
{
    [Theory]
    [InlineData(0, 32)]
    [InlineData(100, 212)]
    [InlineData(-40, -40)]
    [InlineData(37, 98.6)]
    public void Temperature_Imperial_ConvertsCelsiusToFahrenheit(double celsius, double expectedFahrenheit)
    {
        var result = UnitConverter.Temperature(celsius, Units.Imperial);

        Assert.Equal(expectedFahrenheit, result, precision: 6);
    }

    [Theory]
    [InlineData(-12.3)]
    [InlineData(0)]
    [InlineData(21.7)]
    public void Temperature_Metric_ReturnsValueUnchanged(double celsius)
    {
        var result = UnitConverter.Temperature(celsius, Units.Metric);

        Assert.Equal(celsius, result);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1.609344, 1)]
    [InlineData(100, 62.137119)]
    public void WindSpeed_Imperial_ConvertsKilometersPerHourToMilesPerHour(double kmh, double expectedMph)
    {
        var result = UnitConverter.WindSpeed(kmh, Units.Imperial);

        Assert.Equal(expectedMph, result, precision: 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14.4)]
    public void WindSpeed_Metric_ReturnsValueUnchanged(double kmh)
    {
        var result = UnitConverter.WindSpeed(kmh, Units.Metric);

        Assert.Equal(kmh, result);
    }
}

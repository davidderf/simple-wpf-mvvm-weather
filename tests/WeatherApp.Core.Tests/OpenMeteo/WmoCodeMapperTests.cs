using WeatherApp.Core.Models;
using WeatherApp.Core.OpenMeteo;

namespace WeatherApp.Core.Tests.OpenMeteo;

public class WmoCodeMapperTests
{
    // Every code Open-Meteo documents for weather_code (WMO 4677 subset).
    [Theory]
    [InlineData(0, WeatherCondition.Clear, "Clear sky")]
    [InlineData(1, WeatherCondition.PartlyCloudy, "Mainly clear")]
    [InlineData(2, WeatherCondition.PartlyCloudy, "Partly cloudy")]
    [InlineData(3, WeatherCondition.Cloudy, "Overcast")]
    [InlineData(45, WeatherCondition.Fog, "Fog")]
    [InlineData(48, WeatherCondition.Fog, "Freezing fog")]
    [InlineData(51, WeatherCondition.Rain, "Light drizzle")]
    [InlineData(53, WeatherCondition.Rain, "Moderate drizzle")]
    [InlineData(55, WeatherCondition.Rain, "Dense drizzle")]
    [InlineData(56, WeatherCondition.Rain, "Light freezing drizzle")]
    [InlineData(57, WeatherCondition.Rain, "Dense freezing drizzle")]
    [InlineData(61, WeatherCondition.Rain, "Slight rain")]
    [InlineData(63, WeatherCondition.Rain, "Moderate rain")]
    [InlineData(65, WeatherCondition.Rain, "Heavy rain")]
    [InlineData(66, WeatherCondition.Rain, "Light freezing rain")]
    [InlineData(67, WeatherCondition.Rain, "Heavy freezing rain")]
    [InlineData(71, WeatherCondition.Snow, "Slight snowfall")]
    [InlineData(73, WeatherCondition.Snow, "Moderate snowfall")]
    [InlineData(75, WeatherCondition.Snow, "Heavy snowfall")]
    [InlineData(77, WeatherCondition.Snow, "Snow grains")]
    [InlineData(80, WeatherCondition.Showers, "Slight rain showers")]
    [InlineData(81, WeatherCondition.Showers, "Moderate rain showers")]
    [InlineData(82, WeatherCondition.Showers, "Violent rain showers")]
    [InlineData(85, WeatherCondition.Snow, "Slight snow showers")]
    [InlineData(86, WeatherCondition.Snow, "Heavy snow showers")]
    [InlineData(95, WeatherCondition.Thunderstorm, "Thunderstorm")]
    [InlineData(96, WeatherCondition.Thunderstorm, "Thunderstorm with slight hail")]
    [InlineData(99, WeatherCondition.Thunderstorm, "Thunderstorm with heavy hail")]
    public void Map_KnownCode_ReturnsConditionAndDescription(
        int code, WeatherCondition expectedCondition, string expectedDescription)
    {
        var (condition, description) = WmoCodeMapper.Map(code);

        Assert.Equal(expectedCondition, condition);
        Assert.Equal(expectedDescription, description);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(50)]
    [InlineData(100)]
    public void Map_UnknownCode_ReturnsUnknown(int code)
    {
        var (condition, description) = WmoCodeMapper.Map(code);

        Assert.Equal(WeatherCondition.Unknown, condition);
        Assert.Equal("Unknown", description);
    }
}

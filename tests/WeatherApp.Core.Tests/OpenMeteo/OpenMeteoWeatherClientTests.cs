using System.Globalization;
using System.Web;
using WeatherApp.Core.Models;
using WeatherApp.Core.OpenMeteo;
using WeatherApp.Core.Services;
using WeatherApp.Core.Tests.Fakes;
using WeatherApp.Core.Tests.Fixtures;

namespace WeatherApp.Core.Tests.OpenMeteo;

public class OpenMeteoWeatherClientTests
{
    public const string BaseAddress = "https://api.open-meteo.com/";

    public static readonly Location Seattle = new("Seattle", "Washington", "United States", 47.60621, -122.33207);

    private static OpenMeteoWeatherClient CreateClient(FakeHttpMessageHandler handler) =>
        new(handler.CreateClient(BaseAddress));

    [Fact]
    public async Task GetReportAsync_SendsExpectedRequest_WithNoUnitParameters()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("forecast-seattle.json"));

        await CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.open-meteo.com/v1/forecast", request.RequestUri!.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
        Assert.Equal("47.60621", query["latitude"]);
        Assert.Equal("-122.33207", query["longitude"]);
        Assert.Equal(
            "temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,is_day",
            query["current"]);
        Assert.Equal(
            "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max",
            query["daily"]);
        Assert.Equal("auto", query["timezone"]);
        Assert.Equal("7", query["forecast_days"]);
        Assert.Null(query["temperature_unit"]);
        Assert.Null(query["wind_speed_unit"]);
    }

    [Fact]
    public async Task GetReportAsync_FormatsCoordinatesTheSameInEveryCulture()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("forecast-seattle.json"));
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // uses "," as the decimal separator
        try
        {
            await CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        var query = HttpUtility.ParseQueryString(Assert.Single(handler.Requests).RequestUri!.Query);
        Assert.Equal("47.60621", query["latitude"]);
        Assert.Equal("-122.33207", query["longitude"]);
    }

    [Fact]
    public async Task GetReportAsync_MapsCurrentConditions()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("forecast-seattle.json"));

        var report = await CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken);

        Assert.Equal(Seattle, report.Location);
        Assert.Equal(
            new CurrentWeather(
                Temperature: 11.7,
                FeelsLike: 8.3,
                Humidity: 92,
                WindSpeed: 24.5,
                Condition: WeatherCondition.Rain,
                Description: "Light drizzle",
                IsDay: true,
                ObservedAt: new DateTimeOffset(2026, 12, 9, 14, 45, 0, TimeSpan.FromHours(-8))),
            report.Current);
    }

    [Fact]
    public async Task GetReportAsync_ZipsDailyArraysIntoSevenDays()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("forecast-seattle.json"));

        var report = await CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken);

        Assert.Equal(7, report.Daily.Count);
        Assert.Equal(new DailyForecast(new DateOnly(2026, 12, 9), 12.3, 7.8, 83, WeatherCondition.Rain), report.Daily[0]);
        Assert.Equal(new DailyForecast(new DateOnly(2026, 12, 12), 5.9, 2.1, 62, WeatherCondition.Cloudy), report.Daily[3]);
        Assert.Equal(new DailyForecast(new DateOnly(2026, 12, 15), 9.0, 4.7, 41, WeatherCondition.Rain), report.Daily[6]);
    }

    [Fact]
    public async Task GetReportAsync_MissingPrecipitationChance_MapsToNull()
    {
        var json = ApiResponseFixture.Read("forecast-seattle.json").Replace("83,", "null,");
        var handler = FakeHttpMessageHandler.Json(json);

        var report = await CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken);

        Assert.Null(report.Daily[0].PrecipitationChance);
    }

    [Fact]
    public async Task GetReportAsync_DailyArraysOfDifferentLengths_ThrowsBadData()
    {
        var json = ApiResponseFixture.Read("forecast-seattle.json").Replace("12.3,", "");
        var handler = FakeHttpMessageHandler.Json(json);

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.BadDataMessage, ex.Message);
    }

    [Fact]
    public async Task GetReportAsync_MissingCurrentBlock_ThrowsBadData()
    {
        var handler = FakeHttpMessageHandler.Json("""{ "utc_offset_seconds": 0 }""");

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CreateClient(handler).GetReportAsync(Seattle, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.BadDataMessage, ex.Message);
    }
}

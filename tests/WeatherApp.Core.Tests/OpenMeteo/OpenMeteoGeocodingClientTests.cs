using System.Web;
using WeatherApp.Core.Models;
using WeatherApp.Core.OpenMeteo;
using WeatherApp.Core.Tests.Fakes;
using WeatherApp.Core.Tests.Fixtures;

namespace WeatherApp.Core.Tests.OpenMeteo;

public class OpenMeteoGeocodingClientTests
{
    public const string BaseAddress = "https://geocoding-api.open-meteo.com/";

    private static OpenMeteoGeocodingClient CreateClient(FakeHttpMessageHandler handler) =>
        new(handler.CreateClient(BaseAddress));

    [Fact]
    public async Task SearchAsync_SendsExpectedRequest()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-no-results.json"));

        await CreateClient(handler).SearchAsync("New York", TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://geocoding-api.open-meteo.com/v1/search", request.RequestUri!.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(request.RequestUri.Query);
        Assert.Equal("New York", query["name"]);
        Assert.Equal("10", query["count"]);
        Assert.Equal("en", query["language"]);
        Assert.Equal("json", query["format"]);
    }

    [Fact]
    public async Task SearchAsync_TrimsTheQuery()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-no-results.json"));

        await CreateClient(handler).SearchAsync("  Seattle ", TestContext.Current.CancellationToken);

        var query = HttpUtility.ParseQueryString(Assert.Single(handler.Requests).RequestUri!.Query);
        Assert.Equal("Seattle", query["name"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SearchAsync_BlankQuery_ReturnsEmptyWithoutCallingTheApi(string blank)
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-seattle.json"));

        var results = await CreateClient(handler).SearchAsync(blank, TestContext.Current.CancellationToken);

        Assert.Empty(results);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchAsync_MapsEveryResultInOrder()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-seattle.json"));

        var results = await CreateClient(handler).SearchAsync("Seattle", TestContext.Current.CancellationToken);

        Assert.Equal(8, results.Count);
        Assert.Equal(new Location("Seattle", "Washington", "United States", 47.60621, -122.33207), results[0]);
        Assert.Equal(new Location("Seattle", "Jalisco", "Mexico", 20.71951, -103.37311), results[1]);
        Assert.Equal("Seattle-Tacoma International Airport", results[7].Name);
    }

    [Fact]
    public async Task SearchAsync_NoResultsProperty_ReturnsEmpty()
    {
        var handler = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-no-results.json"));

        var results = await CreateClient(handler).SearchAsync("Qzxqzxqzx", TestContext.Current.CancellationToken);

        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_MissingRegionAndCountry_MapsToNull()
    {
        var handler = FakeHttpMessageHandler.Json(
            """{ "results": [ { "name": "Vostok Station", "latitude": -78.46, "longitude": 106.84 } ] }""");

        var results = await CreateClient(handler).SearchAsync("Vostok", TestContext.Current.CancellationToken);

        Assert.Equal(new Location("Vostok Station", null, null, -78.46, 106.84), Assert.Single(results));
    }
}

using System.Net;
using Polly.CircuitBreaker;
using Polly.Timeout;
using WeatherApp.Core.OpenMeteo;
using WeatherApp.Core.Services;
using WeatherApp.Core.Tests.Fakes;

namespace WeatherApp.Core.Tests.OpenMeteo;

/// <summary>
/// Both clients turn every failure into a <see cref="WeatherServiceException"/> with a message for the user
/// (design §4.7), except cancellation by the caller, which must stay an <see cref="OperationCanceledException"/>
/// so the ViewModels can tell it apart from a failure (design §4.6).
/// Each test runs once per client.
/// </summary>
public class OpenMeteoErrorTests
{
    public const string ConnectionMessage = "Couldn't reach the weather service. Check your connection and try again.";
    public const string TimeoutMessage = "The weather service took too long to respond. Try again.";
    public const string BadDataMessage = "The weather service sent data the app couldn't read. Try again later.";

    public enum ApiClient
    {
        Geocoding,
        Weather,
    }

    /// <summary>Makes one request with the chosen client, over the given fake network.</summary>
    private static Task CallApi(ApiClient client, FakeHttpMessageHandler handler, CancellationToken ct) =>
        client switch
        {
            ApiClient.Geocoding => new OpenMeteoGeocodingClient(
                    handler.CreateClient(OpenMeteoGeocodingClientTests.BaseAddress))
                .SearchAsync("Seattle", ct),
            ApiClient.Weather => new OpenMeteoWeatherClient(
                    handler.CreateClient(OpenMeteoWeatherClientTests.BaseAddress))
                .GetReportAsync(OpenMeteoWeatherClientTests.Seattle, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(client)),
        };

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task NetworkFailure_ThrowsConnectionMessage(ApiClient client)
    {
        var cause = new HttpRequestException("No such host is known.");

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, FakeHttpMessageHandler.Throws(cause), TestContext.Current.CancellationToken));

        Assert.Equal(ConnectionMessage, ex.Message);
        Assert.Same(cause, ex.InnerException);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task ErrorStatusCode_ThrowsConnectionMessage(ApiClient client)
    {
        var handler = FakeHttpMessageHandler.Status(HttpStatusCode.InternalServerError);

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, handler, TestContext.Current.CancellationToken));

        Assert.Equal(ConnectionMessage, ex.Message);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task HttpClientTimeout_ThrowsTimeoutMessage(ApiClient client)
    {
        // This is how HttpClient reports its own Timeout: a TaskCanceledException wrapping a TimeoutException,
        // while the caller's token is not canceled.
        var cause = new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.",
            new TimeoutException());

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, FakeHttpMessageHandler.Throws(cause), TestContext.Current.CancellationToken));

        Assert.Equal(TimeoutMessage, ex.Message);
        Assert.Same(cause, ex.InnerException);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task ResiliencePipelineTimeout_ThrowsTimeoutMessage(ApiClient client)
    {
        // Thrown by the retry pipeline (step 4) when an attempt or the whole request runs out of time.
        var cause = new TimeoutRejectedException();

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, FakeHttpMessageHandler.Throws(cause), TestContext.Current.CancellationToken));

        Assert.Equal(TimeoutMessage, ex.Message);
        Assert.Same(cause, ex.InnerException);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task CircuitOpen_ThrowsConnectionMessage(ApiClient client)
    {
        // Thrown by the retry pipeline (step 4) while it stops calling a service that keeps failing.
        var cause = new BrokenCircuitException();

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, FakeHttpMessageHandler.Throws(cause), TestContext.Current.CancellationToken));

        Assert.Equal(ConnectionMessage, ex.Message);
        Assert.Same(cause, ex.InnerException);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task MalformedJson_ThrowsBadDataMessage(ApiClient client)
    {
        var handler = FakeHttpMessageHandler.Json("<html>Service Unavailable</html>");

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => CallApi(client, handler, TestContext.Current.CancellationToken));

        Assert.Equal(BadDataMessage, ex.Message);
    }

    [Theory]
    [InlineData(ApiClient.Geocoding)]
    [InlineData(ApiClient.Weather)]
    public async Task CallerCancels_ThrowsOperationCanceled_NotWrapped(ApiClient client)
    {
        using var cts = new CancellationTokenSource();
        var handler = FakeHttpMessageHandler.Hangs();

        var task = CallApi(client, handler, cts.Token);
        await cts.CancelAsync();

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(cts.Token, ex.CancellationToken);
    }
}

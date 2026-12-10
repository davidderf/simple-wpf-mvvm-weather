using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using WeatherApp.Core.Models;
using WeatherApp.Core.OpenMeteo;
using WeatherApp.Core.Services;
using WeatherApp.Core.Tests.Fakes;
using WeatherApp.Core.Tests.Fixtures;

namespace WeatherApp.Core.Tests.OpenMeteo;

/// <summary>
/// The clients as the app registers them: real dependency injection and the real resilience pipeline,
/// with only the network faked and the retry delay set to zero (design §5.5).
/// </summary>
public class OpenMeteoServiceCollectionExtensionsTests
{
    private static readonly Func<HttpResponseMessage> ForecastOk =
        () => FakeHttpMessageHandler.Response(HttpStatusCode.OK, ApiResponseFixture.Read("forecast-seattle.json"));

    private static ServiceProvider BuildServices(
        FakeHttpMessageHandler network, Action<HttpStandardResilienceOptions>? overrideResilience = null)
    {
        var services = new ServiceCollection();
        services.AddOpenMeteoClients(options =>
        {
            options.Retry.Delay = TimeSpan.Zero; // no real waiting in tests
            overrideResilience?.Invoke(options);
        });
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => network));
        return services.BuildServiceProvider();
    }

    private static Task<WeatherReport> GetSeattleReport(ServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<IWeatherService>().GetReportAsync(OpenMeteoWeatherClientTests.Seattle, ct);

    [Fact]
    public void ConfigureResilience_SetsTheDesignedPolicy()
    {
        var options = new HttpStandardResilienceOptions();

        OpenMeteoServiceCollectionExtensions.ConfigureResilience(options);

        Assert.Equal(3, options.Retry.MaxRetryAttempts);
        Assert.Equal(TimeSpan.FromSeconds(1), options.Retry.Delay);
        Assert.Equal(DelayBackoffType.Exponential, options.Retry.BackoffType);
        Assert.True(options.Retry.UseJitter);
        Assert.True(options.Retry.ShouldRetryAfterHeader);
        Assert.Equal(TimeSpan.FromSeconds(10), options.AttemptTimeout.Timeout);
        Assert.Equal(TimeSpan.FromSeconds(30), options.TotalRequestTimeout.Timeout);
    }

    [Fact]
    public async Task GeocodingService_IsRegistered_WithBaseAddressAndUserAgent()
    {
        var network = FakeHttpMessageHandler.Json(ApiResponseFixture.Read("geocoding-no-results.json"));
        using var services = BuildServices(network);

        await services.GetRequiredService<IGeocodingService>().SearchAsync("Seattle", TestContext.Current.CancellationToken);

        var request = Assert.Single(network.Requests);
        Assert.Equal("https://geocoding-api.open-meteo.com/v1/search", request.RequestUri!.GetLeftPart(UriPartial.Path));
        Assert.Equal("simple-wpf-mvvm-weather", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task WeatherService_IsRegistered_WithBaseAddressAndUserAgent()
    {
        var network = FakeHttpMessageHandler.Sequence(ForecastOk);
        using var services = BuildServices(network);

        await GetSeattleReport(services, TestContext.Current.CancellationToken);

        var request = Assert.Single(network.Requests);
        Assert.Equal("https://api.open-meteo.com/v1/forecast", request.RequestUri!.GetLeftPart(UriPartial.Path));
        Assert.Equal("simple-wpf-mvvm-weather", request.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]      // 408
    [InlineData(HttpStatusCode.TooManyRequests)]     // 429
    [InlineData(HttpStatusCode.InternalServerError)] // 500
    [InlineData(HttpStatusCode.BadGateway)]          // 502
    [InlineData(HttpStatusCode.ServiceUnavailable)]  // 503
    [InlineData(HttpStatusCode.GatewayTimeout)]      // 504
    public async Task TransientErrorThenSuccess_IsRetried(HttpStatusCode transientStatus)
    {
        var network = FakeHttpMessageHandler.Sequence(() => FakeHttpMessageHandler.Response(transientStatus), ForecastOk);
        using var services = BuildServices(network);

        var report = await GetSeattleReport(services, TestContext.Current.CancellationToken);

        Assert.Equal(7, report.Daily.Count);
        Assert.Equal(2, network.Requests.Count);
    }

    [Fact]
    public async Task NetworkFailureThenSuccess_IsRetried()
    {
        var network = FakeHttpMessageHandler.Sequence(() => throw new HttpRequestException("Connection reset."), ForecastOk);
        using var services = BuildServices(network);

        var report = await GetSeattleReport(services, TestContext.Current.CancellationToken);

        Assert.Equal(7, report.Daily.Count);
        Assert.Equal(2, network.Requests.Count);
    }

    [Fact]
    public async Task BadRequest_IsNotRetried()
    {
        var network = FakeHttpMessageHandler.Status(HttpStatusCode.BadRequest);
        using var services = BuildServices(network);

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => GetSeattleReport(services, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.ConnectionMessage, ex.Message);
        Assert.Single(network.Requests);
    }

    [Fact]
    public async Task AlwaysUnavailable_GivesUpAfterThreeRetries()
    {
        var network = FakeHttpMessageHandler.Status(HttpStatusCode.ServiceUnavailable);
        using var services = BuildServices(network);

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => GetSeattleReport(services, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.ConnectionMessage, ex.Message);
        Assert.Equal(4, network.Requests.Count); // the first attempt plus 3 retries
    }

    [Fact]
    public async Task EveryAttemptTimesOut_RetriesThenThrowsTimeoutMessage()
    {
        var network = FakeHttpMessageHandler.Hangs();
        using var services = BuildServices(network, options =>
        {
            options.AttemptTimeout.Timeout = TimeSpan.FromMilliseconds(50);
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
        });

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => GetSeattleReport(services, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.TimeoutMessage, ex.Message);
        Assert.Equal(4, network.Requests.Count);
    }

    [Fact]
    public async Task TotalTimeoutReached_ThrowsTimeoutMessage()
    {
        var network = FakeHttpMessageHandler.Hangs();
        using var services = BuildServices(network, options =>
        {
            options.AttemptTimeout.Timeout = TimeSpan.FromMilliseconds(200);
            options.TotalRequestTimeout.Timeout = TimeSpan.FromMilliseconds(300);
        });
        var stopwatch = Stopwatch.StartNew();

        var ex = await Assert.ThrowsAsync<WeatherServiceException>(
            () => GetSeattleReport(services, TestContext.Current.CancellationToken));

        Assert.Equal(OpenMeteoErrorTests.TimeoutMessage, ex.Message);
        // Stopped by the pipeline's total timeout, not HttpClient's much longer default (100 s).
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Took {stopwatch.Elapsed} to time out.");
    }

    [Fact]
    public async Task CallerCancelsWhileWaitingToRetry_StopsAtOnce()
    {
        var firstRequestFailed = new TaskCompletionSource();
        var network = new FakeHttpMessageHandler((_, _) =>
        {
            firstRequestFailed.TrySetResult();
            return Task.FromResult(FakeHttpMessageHandler.Response(HttpStatusCode.ServiceUnavailable));
        });
        using var services = BuildServices(network, options =>
        {
            options.Retry.Delay = TimeSpan.FromSeconds(10); // a long wait before the retry...
            options.Retry.UseJitter = false;
        });
        using var cts = new CancellationTokenSource();

        var load = GetSeattleReport(services, cts.Token);
        await firstRequestFailed.Task;
        var stopwatch = Stopwatch.StartNew();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2), $"Took {stopwatch.Elapsed} to stop."); // ...is cut short
        Assert.Single(network.Requests);
    }
}

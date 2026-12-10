using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.OpenMeteo;

/// <summary>Registers the Open-Meteo clients with retries and timeouts (design §5.5).</summary>
public static class OpenMeteoServiceCollectionExtensions
{
    /// <summary>Identifies the app to Open-Meteo. It names the app only, with no user details.</summary>
    public const string UserAgent = "simple-wpf-mvvm-weather";

    /// <summary>
    /// Registers <see cref="IGeocodingService"/> and <see cref="IWeatherService"/> as typed HTTP clients
    /// behind the standard resilience handler.
    /// </summary>
    /// <param name="overrideResilience">
    /// Runs after <see cref="ConfigureResilience"/>, so tests can, for example, set the retry delay to zero.
    /// </param>
    public static IServiceCollection AddOpenMeteoClients(
        this IServiceCollection services,
        Action<HttpStandardResilienceOptions>? overrideResilience = null)
    {
        void Configure(HttpStandardResilienceOptions options)
        {
            ConfigureResilience(options);
            overrideResilience?.Invoke(options);
        }

        services.AddHttpClient<IGeocodingService, OpenMeteoGeocodingClient>(http =>
            {
                http.BaseAddress = new Uri("https://geocoding-api.open-meteo.com/");
                http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            })
            .AddStandardResilienceHandler(Configure);

        services.AddHttpClient<IWeatherService, OpenMeteoWeatherClient>(http =>
            {
                http.BaseAddress = new Uri("https://api.open-meteo.com/");
                http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            })
            .AddStandardResilienceHandler(Configure);

        return services;
    }

    /// <summary>
    /// The retry policy from design §5.5. The standard handler already retries only transient failures
    /// (HTTP 408, 429 and 5xx, network errors and attempt timeouts), so other 4xx errors fail at once,
    /// and its circuit breaker keeps the library defaults.
    /// </summary>
    public static void ConfigureResilience(HttpStandardResilienceOptions options)
    {
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.Delay = TimeSpan.FromSeconds(1);
        options.Retry.BackoffType = DelayBackoffType.Exponential;
        options.Retry.UseJitter = true;
        options.Retry.ShouldRetryAfterHeader = true;
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(10);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
    }
}

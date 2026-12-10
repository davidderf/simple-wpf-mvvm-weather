using System.Net.Http.Json;
using System.Text.Json;
using Polly.CircuitBreaker;
using Polly.Timeout;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.OpenMeteo;

/// <summary>
/// The request, JSON and error handling shared by both Open-Meteo clients (design §4.7).
/// </summary>
internal static class OpenMeteoHttp
{
    internal const string ConnectionMessage = "Couldn't reach the weather service. Check your connection and try again.";
    internal const string TimeoutMessage = "The weather service took too long to respond. Try again.";
    internal const string BadDataMessage = "The weather service sent data the app couldn't read. Try again later.";

    // Missing required values or nulls in non-nullable properties are treated as bad data.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>
    /// GETs <paramref name="relativeUrl"/>, reads the JSON body as <typeparamref name="TDto"/> and maps it.
    /// Every failure becomes a <see cref="WeatherServiceException"/>, except cancellation through
    /// <paramref name="ct"/>, which is rethrown as is.
    /// </summary>
    public static async Task<TResult> GetAsync<TDto, TResult>(
        HttpClient http, string relativeUrl, Func<TDto, TResult> map, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(relativeUrl, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var dto = await response.Content.ReadFromJsonAsync<TDto>(JsonOptions, ct).ConfigureAwait(false)
                ?? throw new JsonException("The response body was empty.");
            return map(dto);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutRejectedException)
        {
            // Canceled, but not by the caller: HttpClient's own timeout, or the resilience pipeline's
            // attempt or total timeout.
            throw new WeatherServiceException(TimeoutMessage, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or BrokenCircuitException)
        {
            // BrokenCircuitException: the pipeline has stopped calling a service that keeps failing.
            throw new WeatherServiceException(ConnectionMessage, ex);
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new WeatherServiceException(BadDataMessage, ex);
        }
    }
}

using WeatherApp.Core.Models;

namespace WeatherApp.Core.Services;

public interface IGeocodingService
{
    /// <summary>Finds places matching a city name. Returns an empty list when nothing matches.</summary>
    /// <exception cref="WeatherServiceException">The service could not be reached or sent bad data.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled through <paramref name="ct"/>.</exception>
    Task<IReadOnlyList<Location>> SearchAsync(string query, CancellationToken ct);
}

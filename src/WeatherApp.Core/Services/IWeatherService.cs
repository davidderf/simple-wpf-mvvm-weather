using WeatherApp.Core.Models;

namespace WeatherApp.Core.Services;

public interface IWeatherService
{
    /// <summary>Gets current conditions and a 7-day forecast, in metric units.</summary>
    /// <exception cref="WeatherServiceException">The service could not be reached or sent bad data.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled through <paramref name="ct"/>.</exception>
    Task<WeatherReport> GetReportAsync(Location location, CancellationToken ct);
}

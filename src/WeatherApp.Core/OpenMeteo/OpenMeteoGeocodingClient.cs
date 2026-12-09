using WeatherApp.Core.Models;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.OpenMeteo;

/// <summary>City search through the Open-Meteo geocoding API (design §5.1).</summary>
public sealed class OpenMeteoGeocodingClient(HttpClient http) : IGeocodingService
{
    public async Task<IReadOnlyList<Location>> SearchAsync(string query, CancellationToken ct)
    {
        var name = query.Trim();
        if (name.Length == 0)
        {
            return [];
        }

        var url = $"v1/search?name={Uri.EscapeDataString(name)}&count=10&language=en&format=json";
        return await OpenMeteoHttp.GetAsync<GeocodingResponse, IReadOnlyList<Location>>(http, url, Map, ct)
            .ConfigureAwait(false);
    }

    // When nothing matches, Open-Meteo leaves out the "results" property.
    private static IReadOnlyList<Location> Map(GeocodingResponse response) =>
        response.Results is null
            ? []
            : [.. response.Results.Select(r => new Location(r.Name, r.Admin1, r.Country, r.Latitude, r.Longitude))];

    // Optional values have a default; everything else must be present (see OpenMeteoHttp's JSON options).
    private sealed record GeocodingResponse(IReadOnlyList<GeocodingResult>? Results = null);

    private sealed record GeocodingResult(
        string Name, double Latitude, double Longitude, string? Admin1 = null, string? Country = null);
}

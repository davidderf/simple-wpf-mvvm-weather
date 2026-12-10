using WeatherApp.Core.Models;

namespace WeatherApp.Core.Services;

public interface ISettingsService
{
    /// <summary>
    /// Reads the saved settings. Returns <see cref="AppSettings.Default"/> if there are none or they
    /// can't be read; never throws.
    /// </summary>
    AppSettings Load();

    /// <summary>
    /// Saves the settings. Best effort: a save error leaves the previous settings as they were,
    /// because losing a setting must never break the app.
    /// </summary>
    /// <exception cref="OperationCanceledException">The save was canceled through <paramref name="ct"/>.</exception>
    Task SaveAsync(AppSettings settings, CancellationToken ct);

    /// <summary>Completes once every save started so far has finished. Never throws.</summary>
    Task WaitForPendingSavesAsync();
}

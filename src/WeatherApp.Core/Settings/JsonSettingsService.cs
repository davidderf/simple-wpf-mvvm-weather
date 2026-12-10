using System.Text.Json;
using System.Text.Json.Serialization;
using WeatherApp.Core.Models;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.Settings;

/// <summary>Keeps <see cref="AppSettings"/> in a JSON file (design §6).</summary>
/// <param name="filePath">Where the file lives. The app uses <see cref="DefaultFilePath"/>; tests use a temp folder.</param>
public sealed class JsonSettingsService(string filePath) : ISettingsService
{
    // Indented, with units written as text ("Imperial"), so the file is easy to read.
    // Unknown unit names, numbers for units, and nulls in required values count as unreadable.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    /// <summary><c>%LocalAppData%\WeatherApp\settings.json</c></summary>
    public static string DefaultFilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WeatherApp", "settings.json");

    public AppSettings Load()
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            return JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions) ?? AppSettings.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Missing (first run), locked or corrupt: start with the defaults rather than fail.
            return AppSettings.Default;
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        // Write a temp file, then swap it in, so a crash mid-write can't leave a half-written settings file.
        var tempFilePath = filePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            await using (var stream = File.Create(tempFilePath))
            {
                await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, ct).ConfigureAwait(false);
            }

            File.Move(tempFilePath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: the previous settings file is untouched, and the app carries on.
        }
        finally
        {
            // Only still there if the save failed or was canceled.
            DeleteIfExists(tempFilePath);
        }
    }

    private static void DeleteIfExists(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing more to do; the next successful save overwrites it.
        }
    }
}

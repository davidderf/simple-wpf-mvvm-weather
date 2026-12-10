using System.Text.Json;

using WeatherApp.Core.Models;
using WeatherApp.Core.Settings;
using WeatherApp.Core.Tests.Fakes;

namespace WeatherApp.Core.Tests.Settings;

/// <summary>Each test gets its own empty folder under the system temp folder, deleted afterwards.</summary>
public sealed class JsonSettingsServiceTests : IDisposable
{
    private static readonly Location Seattle = new("Seattle", "Washington", "United States", 47.60621, -122.33207);

    private readonly string _testFolder =
        Directory.CreateTempSubdirectory("simple-wpf-mvvm-weather-tests-").FullName;

    private string SettingsFilePath => Path.Combine(_testFolder, "WeatherApp", "settings.json");

    private JsonSettingsService CreateService() => new(SettingsFilePath);

    private void WriteSettingsFile(string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
        File.WriteAllText(SettingsFilePath, contents);
    }

    public void Dispose() => Directory.Delete(_testFolder, recursive: true);

    [Fact]
    public void DefaultFilePath_IsInLocalAppData()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WeatherApp", "settings.json");

        Assert.Equal(expected, JsonSettingsService.DefaultFilePath);
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        Assert.Equal(AppSettings.Default, CreateService().Load());
    }

    [Fact]
    public async Task SaveThenLoad_ReturnsTheSavedSettings()
    {
        var saved = new AppSettings(Seattle, Units.Imperial);

        await CreateService().SaveAsync(saved, TestContext.Current.CancellationToken);
        var loaded = CreateService().Load();

        Assert.Equal(saved, loaded);
    }

    [Fact]
    public async Task SaveThenLoad_WithNoLocation_ReturnsTheSavedSettings()
    {
        var saved = new AppSettings(LastLocation: null, Units.Imperial);

        await CreateService().SaveAsync(saved, TestContext.Current.CancellationToken);

        Assert.Equal(saved, CreateService().Load());
    }

    [Fact]
    public async Task Save_WritesReadableJson_WithUnitsAsText()
    {
        await CreateService().SaveAsync(new AppSettings(Seattle, Units.Imperial), TestContext.Current.CancellationToken);

        var json = File.ReadAllText(SettingsFilePath);
        Assert.Contains("\"units\": \"Imperial\"", json);
        Assert.Contains("\"name\": \"Seattle\"", json);
    }

    [Fact]
    public async Task Save_StoresOnlyTheLocationFields_NotTheDisplayNames()
    {
        await CreateService().SaveAsync(new AppSettings(Seattle, Units.Imperial), TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(File.ReadAllText(SettingsFilePath));
        var storedFields = json.RootElement.GetProperty("lastLocation").EnumerateObject().Select(field => field.Name);
        Assert.Equal(["name", "region", "country", "latitude", "longitude"], storedFields);
    }

    // Overlapping saves only collide when their file writes happen to coincide, so each test repeats
    // the overlap over several rounds to make a lost save near certain to show.
    private const int OverlapRounds = 20;
    private const int SavesPerRound = 100;

    /// <summary>Alternates units, starting differently each round, so the expected last value changes too.</summary>
    private static AppSettings OverlappingSave(int round, int index) =>
        new(Seattle, (round + index) % 2 == 0 ? Units.Metric : Units.Imperial);

    private static AppSettings LastSaveOfRound(int round) => OverlappingSave(round, SavesPerRound - 1);

    [Fact]
    public async Task OverlappingSaves_LeaveTheLastSettingsSaved_AndNoTemporaryFile()
    {
        var service = CreateService();

        for (var round = 0; round < OverlapRounds; round++)
        {
            var saves = Enumerable.Range(0, SavesPerRound)
                .Select(index => service.SaveAsync(OverlappingSave(round, index), TestContext.Current.CancellationToken))
                .ToList();
            await Task.WhenAll(saves);

            Assert.Equal(LastSaveOfRound(round), CreateService().Load());
            var file = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(SettingsFilePath)!));
            Assert.Equal(SettingsFilePath, file);
        }
    }

    [Fact]
    public async Task WaitForPendingSaves_ReturnsOnceEverySaveStartedIsWritten()
    {
        var service = CreateService();

        for (var round = 0; round < OverlapRounds; round++)
        {
            for (var index = 0; index < SavesPerRound; index++)
            {
                _ = service.SaveAsync(OverlappingSave(round, index), TestContext.Current.CancellationToken);
            }

            await service.WaitForPendingSavesAsync();

            Assert.Equal(LastSaveOfRound(round), CreateService().Load());
        }
    }

    [Fact]
    public async Task Save_StartedOnABlockedUIThread_StillFinishes()
    {
        var service = CreateService();
        var uiContext = SynchronizationContext.Current;
        Task save;
        try
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedSynchronizationContext());
            save = service.SaveAsync(new AppSettings(Seattle, Units.Imperial), TestContext.Current.CancellationToken);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(uiContext);
        }

        // The app waits like this at exit, while its UI thread is blocked.
        await service.WaitForPendingSavesAsync().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(save.IsCompletedSuccessfully);
        Assert.Equal(Units.Imperial, CreateService().Load().Units);
    }

    [Fact]
    public async Task WaitForPendingSaves_WithNothingSaved_ReturnsAtOnce()
    {
        await CreateService().WaitForPendingSavesAsync();
    }

    [Fact]
    public async Task Save_LeavesNoTemporaryFileBehind()
    {
        await CreateService().SaveAsync(new AppSettings(Seattle, Units.Metric), TestContext.Current.CancellationToken);

        var file = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(SettingsFilePath)!));
        Assert.Equal(SettingsFilePath, file);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json at all")]
    [InlineData("""{ "lastLocation": { "name": "Seattle" """)]                      // cut off mid-write
    [InlineData("""[1, 2, 3]""")]                                                     // JSON, wrong shape
    [InlineData("""{ "lastLocation": null, "units": "Kelvin" }""")]                  // unknown unit
    [InlineData("""{ "lastLocation": null, "units": 7 }""")]                         // unit as a number
    [InlineData("""{ "lastLocation": { "name": null, "latitude": 1, "longitude": 2 }, "units": "Metric" }""")]
    public void Load_UnreadableFile_ReturnsDefaults(string contents)
    {
        WriteSettingsFile(contents);

        Assert.Equal(AppSettings.Default, CreateService().Load());
    }

    [Fact]
    public async Task Save_WhenTheWriteFails_DoesNotThrowAndKeepsThePreviousFile()
    {
        var previous = new AppSettings(Seattle, Units.Imperial);
        await CreateService().SaveAsync(previous, TestContext.Current.CancellationToken);
        var previousJson = File.ReadAllText(SettingsFilePath);
        // Hold the settings file open with no sharing, so nothing can replace it.
        using (File.Open(SettingsFilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await CreateService().SaveAsync(AppSettings.Default, TestContext.Current.CancellationToken);
        }

        Assert.Equal(previousJson, File.ReadAllText(SettingsFilePath));
        Assert.Equal(previous, CreateService().Load());
    }

    [Fact]
    public async Task Save_FailingPartWayThroughWriting_KeepsThePreviousFile()
    {
        var previous = new AppSettings(Seattle, Units.Imperial);
        await CreateService().SaveAsync(previous, TestContext.Current.CancellationToken);
        // JSON has no NaN, so the serializer throws after it has already written part of the file.
        var unwritable = new AppSettings(Seattle with { Latitude = double.NaN }, Units.Metric);

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateService().SaveAsync(unwritable, TestContext.Current.CancellationToken));

        Assert.Equal(previous, CreateService().Load());
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(SettingsFilePath)!)); // no temp file left behind
    }

    [Fact]
    public async Task Save_WhenCanceled_ThrowsAndKeepsThePreviousFile()
    {
        var previous = new AppSettings(Seattle, Units.Imperial);
        await CreateService().SaveAsync(previous, TestContext.Current.CancellationToken);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService().SaveAsync(AppSettings.Default, cts.Token));

        Assert.Equal(previous, CreateService().Load());
    }
}

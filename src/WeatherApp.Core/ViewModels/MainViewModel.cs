using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WeatherApp.Core.Models;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.ViewModels;

/// <summary>The root of the window: the selected location, its weather and the load state (design §4.4–§4.6).</summary>
public sealed partial class MainViewModel : ObservableObject
{
    public const string CanceledMessage = "Request canceled";

    private readonly IWeatherService _weatherService;
    private readonly ISettingsService _settingsService;
    private readonly TimeProvider _timeProvider;

    /// <summary>The load in progress; null when none is running.</summary>
    private CancellationTokenSource? _currentLoad;

    /// <summary>The report on screen, always metric. Kept so a unit toggle needs no new request (D6).</summary>
    private WeatherReport? _shownReport;

    /// <summary>The location in the settings file: the last one whose forecast loaded.</summary>
    private Location? _savedLocation;

    public MainViewModel(
        SearchViewModel search,
        IWeatherService weatherService,
        ISettingsService settingsService,
        TimeProvider timeProvider)
    {
        Search = search;
        _weatherService = weatherService;
        _settingsService = settingsService;
        _timeProvider = timeProvider;
        Units = AppSettings.Default.Units;
        Forecast = [];

        search.LocationSelected += (_, location) => SelectLocationCommand.Execute(location);
    }

    public SearchViewModel Search { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    [NotifyCanExecuteChangedFor(nameof(RetryCommand))]
    public partial ViewState State { get; set; }

    /// <summary>The location being loaded or shown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyPropertyChangedFor(nameof(LocationName))]
    public partial Location? SelectedLocation { get; set; }

    /// <summary>For example "Seattle, Washington, United States"; null when no location is selected.</summary>
    public string? LocationName => SelectedLocation?.FullName;

    [ObservableProperty]
    public partial Units Units { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>A short note, such as "Request canceled"; cleared when the next load starts.</summary>
    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    /// <summary>When the shown forecast was loaded, in local time.</summary>
    [ObservableProperty]
    public partial DateTimeOffset? LastUpdated { get; set; }

    [ObservableProperty]
    public partial CurrentConditionsViewModel? CurrentConditions { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<DayForecastViewModel> Forecast { get; set; }

    /// <summary>Restores the saved settings and loads the saved location, if any.</summary>
    public async Task InitializeAsync()
    {
        var settings = _settingsService.Load();
        Units = settings.Units;
        _savedLocation = settings.LastLocation;

        if (settings.LastLocation is { } location)
        {
            await LoadAsync(location);
        }
    }

    /// <summary>
    /// Runs when a search result is picked. Any load still running is canceled first.
    /// The location whose report is shown isn't loaded again: only Refresh reloads it.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task SelectLocationAsync(Location location)
    {
        if (location == _shownReport?.Location)
        {
            // A refresh of it that is still running is left to finish.
            if (!(State == ViewState.Loading && location == SelectedLocation))
            {
                ShowTheShownReportAgain();
            }

            return Task.CompletedTask;
        }

        return LoadAsync(location);
    }

    /// <summary>
    /// Goes back to the report on screen, for example from another place's error or from a load still
    /// running, which is canceled quietly as a replaced load.
    /// </summary>
    private void ShowTheShownReportAgain()
    {
        var runningLoad = _currentLoad;
        _currentLoad = null;
        runningLoad?.Cancel();

        SelectedLocation = _shownReport!.Location;
        ErrorMessage = null;
        StatusMessage = null;
        State = ViewState.Loaded;
    }

    private bool HasLocation() => SelectedLocation is not null;

    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(HasLocation))]
    private Task RefreshAsync() => LoadAsync(SelectedLocation!);

    private bool IsInError() => State == ViewState.Error;

    /// <summary>The Retry button in the Error state; separate from the automatic retries (§5.5).</summary>
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(IsInError))]
    private Task RetryAsync() => LoadAsync(SelectedLocation!);

    private bool IsLoading() => State == ViewState.Loading;

    [RelayCommand(CanExecute = nameof(IsLoading))]
    private void Cancel() => _currentLoad?.Cancel();

    /// <summary>Switches °F/°C and mph/km/h using the report already loaded; makes no request (D6).</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleUnitsAsync()
    {
        Units = Units == Units.Imperial ? Units.Metric : Units.Imperial;
        ShowReport(_shownReport);
        await _settingsService.SaveAsync(new AppSettings(_savedLocation, Units), CancellationToken.None);
    }

    private async Task LoadAsync(Location location)
    {
        // Make this load the current one before canceling the previous load, so the previous load
        // sees it was replaced (and stays quiet) rather than canceled by the user.
        using var thisLoad = new CancellationTokenSource();
        var previousLoad = _currentLoad;
        _currentLoad = thisLoad;
        previousLoad?.Cancel();

        SelectedLocation = location;
        ErrorMessage = null;
        StatusMessage = null;
        State = ViewState.Loading;

        try
        {
            var report = await _weatherService.GetReportAsync(location, thisLoad.Token);
            if (_currentLoad != thisLoad)
            {
                return; // replaced by a newer load
            }

            LastUpdated = _timeProvider.GetLocalNow();
            ShowReport(report);
            State = ViewState.Loaded;
            _savedLocation = location;
            await _settingsService.SaveAsync(new AppSettings(location, Units), CancellationToken.None);
        }
        catch (OperationCanceledException) when (thisLoad.IsCancellationRequested)
        {
            if (_currentLoad != thisLoad)
            {
                return; // replaced by a newer load, which now owns the screen
            }

            // The user pressed Cancel: go back to what was shown before (design §4.5).
            SelectedLocation = _shownReport?.Location;
            State = _shownReport is null ? ViewState.Empty : ViewState.Loaded;
            StatusMessage = CanceledMessage;
        }
        catch (WeatherServiceException ex)
        {
            if (_currentLoad != thisLoad)
            {
                return;
            }

            ErrorMessage = ex.Message;
            State = ViewState.Error;
        }
        finally
        {
            if (_currentLoad == thisLoad)
            {
                _currentLoad = null;
            }
        }
    }

    /// <summary>Builds the display ViewModels for <paramref name="report"/> in the current units.</summary>
    private void ShowReport(WeatherReport? report)
    {
        _shownReport = report;
        if (report is null)
        {
            return;
        }

        var today = DateOnly.FromDateTime(report.Current.ObservedAt.DateTime);
        CurrentConditions = new CurrentConditionsViewModel(report.Current, Units);
        Forecast = [.. report.Daily.Select(day => new DayForecastViewModel(day, Units, today))];
    }
}

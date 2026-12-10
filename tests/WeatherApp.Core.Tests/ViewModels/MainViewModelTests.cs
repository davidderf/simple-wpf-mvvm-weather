using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WeatherApp.Core.Models;
using WeatherApp.Core.Services;
using WeatherApp.Core.Tests.Fakes;
using WeatherApp.Core.ViewModels;

namespace WeatherApp.Core.Tests.ViewModels;

public class MainViewModelTests
{
    private static readonly Location Seattle = new("Seattle", "Washington", "United States", 47.60621, -122.33207);
    private static readonly Location Portland = new("Portland", "Oregon", "United States", 45.52345, -122.67621);

    // 22:45 UTC is 14:45 in Seattle (UTC-8 in December).
    private static readonly TimeZoneInfo PacificStandardTime =
        TimeZoneInfo.CreateCustomTimeZone("Test Pacific", TimeSpan.FromHours(-8), "Test Pacific", "Test Pacific");
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 22, 45, 0, TimeSpan.Zero);

    private readonly IWeatherService _weatherService = Substitute.For<IWeatherService>();
    private readonly ISettingsService _settingsService = Substitute.For<ISettingsService>();
    private readonly SearchViewModel _search = new(Substitute.For<IGeocodingService>());
    private readonly MainViewModel _viewModel;

    public MainViewModelTests()
    {
        _settingsService.Load().Returns(AppSettings.Default);
        _viewModel = new MainViewModel(
            _search, _weatherService, _settingsService, new FixedTimeProvider(Now, PacificStandardTime));
    }

    /// <summary>A report like the captured Seattle forecast: 7 days from Wednesday, December 9.</summary>
    private static WeatherReport ReportFor(Location location, double temperature = 11.7)
    {
        var observedAt = new DateTimeOffset(2026, 12, 9, 14, 45, 0, TimeSpan.FromHours(-8));
        return new WeatherReport(
            location,
            new CurrentWeather(temperature, 8.3, 92, 24.5, WeatherCondition.Rain, "Light drizzle", IsDay: true, observedAt),
            [.. Enumerable.Range(0, 7).Select(day => new DailyForecast(
                new DateOnly(2026, 12, 9).AddDays(day), High: 12.3, Low: 7.8, PrecipitationChance: 83, WeatherCondition.Rain))]);
    }

    private void WeatherReturns(Location location, WeatherReport report) =>
        _weatherService.GetReportAsync(location, Arg.Any<CancellationToken>()).Returns(report);

    /// <summary>The service never answers until the load is canceled, like a slow network.</summary>
    private void WeatherHangsUntilCanceled(Location location) =>
        _weatherService.GetReportAsync(location, Arg.Any<CancellationToken>())
            .Returns(call => WaitUntilCanceled(call.Arg<CancellationToken>()));

    private static async Task<WeatherReport> WaitUntilCanceled(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new UnreachableException();
    }

    private Task Select(Location location) => _viewModel.SelectLocationCommand.ExecuteAsync(location);

    private async Task LoadSeattle()
    {
        WeatherReturns(Seattle, ReportFor(Seattle));
        await Select(Seattle);
        _weatherService.ClearReceivedCalls();
        _settingsService.ClearReceivedCalls();
    }

    // ---- 1. Loading ----

    [Fact]
    public void Initially_IsEmpty_InImperialUnits()
    {
        Assert.Equal(ViewState.Empty, _viewModel.State);
        Assert.Equal(Units.Imperial, _viewModel.Units);
        Assert.Null(_viewModel.SelectedLocation);
        Assert.Null(_viewModel.LocationName);
        Assert.Null(_viewModel.CurrentConditions);
        Assert.Empty(_viewModel.Forecast);
    }

    [Fact]
    public async Task SelectLocation_IsLoadingUntilTheReportArrives()
    {
        var pendingReport = new TaskCompletionSource<WeatherReport>();
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>()).Returns(pendingReport.Task);

        var load = Select(Seattle);

        Assert.Equal(ViewState.Loading, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
        Assert.Equal("Seattle, Washington, United States", _viewModel.LocationName);
        pendingReport.SetResult(ReportFor(Seattle));
        await load;
        Assert.Equal(ViewState.Loaded, _viewModel.State);
    }

    [Fact]
    public async Task SelectLocation_ShowsTheReport_InTheSelectedUnits()
    {
        await LoadSeattle();

        Assert.Equal("53°F", _viewModel.CurrentConditions!.Temperature);
        Assert.Equal(7, _viewModel.Forecast.Count);
        Assert.Equal("Today", _viewModel.Forecast[0].DayName);
        Assert.Equal("54°", _viewModel.Forecast[0].High);
    }

    [Fact]
    public async Task SelectLocation_RecordsWhenItWasUpdated_InLocalTime()
    {
        await LoadSeattle();

        Assert.Equal(new DateTimeOffset(2026, 12, 9, 14, 45, 0, TimeSpan.FromHours(-8)), _viewModel.LastUpdated);
    }

    [Fact]
    public async Task LocationName_LeavesOutMissingRegionAndCountry()
    {
        var vostok = new Location("Vostok Station", null, null, -78.46, 106.84);
        WeatherReturns(vostok, ReportFor(vostok));

        await Select(vostok);

        Assert.Equal("Vostok Station", _viewModel.LocationName);
    }

    [Fact]
    public async Task LoadFails_ShowsTheError()
    {
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>())
            .ThrowsAsync(new WeatherServiceException("Couldn't reach the weather service."));

        await Select(Seattle);

        Assert.Equal(ViewState.Error, _viewModel.State);
        Assert.Equal("Couldn't reach the weather service.", _viewModel.ErrorMessage);
        Assert.True(_viewModel.RetryCommand.CanExecute(null));
    }

    [Fact]
    public async Task Retry_AfterAFailure_LoadsAgain()
    {
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>()).Returns(
            _ => throw new WeatherServiceException("Couldn't reach the weather service."),
            _ => Task.FromResult(ReportFor(Seattle)));
        await Select(Seattle);

        await _viewModel.RetryCommand.ExecuteAsync(null);

        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Null(_viewModel.ErrorMessage);
    }

    [Fact]
    public async Task Retry_CanOnlyRunAfterAFailure()
    {
        Assert.False(_viewModel.RetryCommand.CanExecute(null));
        await LoadSeattle();
        Assert.False(_viewModel.RetryCommand.CanExecute(null));
    }

    [Fact]
    public async Task Refresh_ReloadsTheSelectedLocation()
    {
        Assert.False(_viewModel.RefreshCommand.CanExecute(null));
        await LoadSeattle();
        WeatherReturns(Seattle, ReportFor(Seattle, temperature: 20));

        Assert.True(_viewModel.RefreshCommand.CanExecute(null));
        await _viewModel.RefreshCommand.ExecuteAsync(null);

        await _weatherService.Received(1).GetReportAsync(Seattle, Arg.Any<CancellationToken>());
        Assert.Equal("68°F", _viewModel.CurrentConditions!.Temperature);
    }

    [Fact]
    public async Task WhileLoading_ThePreviousReportStaysVisible()
    {
        await LoadSeattle();
        var seattleConditions = _viewModel.CurrentConditions;
        _weatherService.GetReportAsync(Portland, Arg.Any<CancellationToken>())
            .Returns(new TaskCompletionSource<WeatherReport>().Task);

        _ = Select(Portland);

        Assert.Equal(ViewState.Loading, _viewModel.State);
        Assert.Same(seattleConditions, _viewModel.CurrentConditions);
    }

    // ---- 2. Cancel ----

    [Fact]
    public async Task Cancel_CanOnlyRunWhileLoading()
    {
        Assert.False(_viewModel.CancelCommand.CanExecute(null));
        WeatherHangsUntilCanceled(Seattle);

        var load = Select(Seattle);
        Assert.True(_viewModel.CancelCommand.CanExecute(null));
        _viewModel.CancelCommand.Execute(null);
        await load;

        Assert.False(_viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cancel_WithAPreviousReport_GoesBackToIt()
    {
        await LoadSeattle();
        var seattleConditions = _viewModel.CurrentConditions;
        WeatherHangsUntilCanceled(Portland);

        var load = Select(Portland);
        _viewModel.CancelCommand.Execute(null);
        await load;

        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
        Assert.Same(seattleConditions, _viewModel.CurrentConditions);
        Assert.Equal("Request canceled", _viewModel.StatusMessage);
    }

    [Fact]
    public async Task Cancel_WithNoPreviousReport_GoesBackToEmpty()
    {
        WeatherHangsUntilCanceled(Seattle);

        var load = Select(Seattle);
        _viewModel.CancelCommand.Execute(null);
        await load;

        Assert.Equal(ViewState.Empty, _viewModel.State);
        Assert.Null(_viewModel.SelectedLocation);
        Assert.Equal("Request canceled", _viewModel.StatusMessage);
    }

    [Fact]
    public async Task NewSelection_CancelsTheLoadStillRunning_WithoutShowingACancel()
    {
        var seattleToken = CancellationToken.None;
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>()).Returns(call =>
        {
            seattleToken = call.Arg<CancellationToken>();
            return CanceledInsideTheCancelCall(seattleToken);
        });
        WeatherReturns(Portland, ReportFor(Portland));
        var seattleLoad = Select(Seattle);
        // Record every value shown while Portland replaces Seattle, not just the final ones.
        var statusMessagesShown = new List<string?>();
        var statesShown = new List<ViewState>();
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.StatusMessage)) statusMessagesShown.Add(_viewModel.StatusMessage);
            if (e.PropertyName == nameof(MainViewModel.State)) statesShown.Add(_viewModel.State);
        };

        await Select(Portland);
        await seattleLoad;

        Assert.True(seattleToken.IsCancellationRequested);
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Portland, _viewModel.SelectedLocation);
        // Replaced by a new load, not canceled by the user: no "Request canceled" or empty panel, even briefly.
        Assert.DoesNotContain(MainViewModel.CanceledMessage, statusMessagesShown);
        Assert.DoesNotContain(ViewState.Empty, statesShown);
    }

    /// <summary>
    /// Like a service whose task is canceled from inside the Cancel() call itself, so the code awaiting it
    /// resumes before Cancel() returns.
    /// </summary>
    private static Task<WeatherReport> CanceledInsideTheCancelCall(CancellationToken ct)
    {
        var report = new TaskCompletionSource<WeatherReport>(); // runs continuations inline
        ct.Register(() => report.TrySetCanceled(ct));
        return report.Task;
    }

    [Fact]
    public async Task NextLoad_ClearsTheCanceledMessage()
    {
        WeatherHangsUntilCanceled(Portland);
        var load = Select(Portland);
        _viewModel.CancelCommand.Execute(null);
        await load;

        await LoadSeattle();

        Assert.Null(_viewModel.StatusMessage);
    }

    // ---- 3. Unit toggle ----

    [Fact]
    public async Task ToggleUnits_UpdatesTheDisplay_WithoutCallingTheService()
    {
        await LoadSeattle();

        await _viewModel.ToggleUnitsCommand.ExecuteAsync(null);

        Assert.Equal(Units.Metric, _viewModel.Units);
        Assert.Equal("12°C", _viewModel.CurrentConditions!.Temperature);
        Assert.Equal("12°", _viewModel.Forecast[0].High);
        await _weatherService.DidNotReceive().GetReportAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToggleUnits_SavesTheSettings()
    {
        await LoadSeattle();

        await _viewModel.ToggleUnitsCommand.ExecuteAsync(null);

        await _settingsService.Received(1).SaveAsync(new AppSettings(Seattle, Units.Metric), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToggleUnits_WithNothingLoaded_SavesTheUnits()
    {
        await _viewModel.InitializeAsync();

        await _viewModel.ToggleUnitsCommand.ExecuteAsync(null);

        await _settingsService.Received(1).SaveAsync(new AppSettings(null, Units.Metric), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ToggleUnits_DuringALoad_DoesNotCancelIt()
    {
        var loadToken = CancellationToken.None;
        var pendingReport = new TaskCompletionSource<WeatherReport>();
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>()).Returns(call =>
        {
            loadToken = call.Arg<CancellationToken>();
            return pendingReport.Task;
        });

        var load = Select(Seattle);
        await _viewModel.ToggleUnitsCommand.ExecuteAsync(null);
        pendingReport.SetResult(ReportFor(Seattle));
        await load;

        Assert.False(loadToken.IsCancellationRequested);
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal("12°C", _viewModel.CurrentConditions!.Temperature); // shown in the newly selected units
    }

    // ---- 4. Startup and settings ----

    [Fact]
    public async Task Initialize_WithASavedLocation_RestoresUnitsAndLoadsIt()
    {
        _settingsService.Load().Returns(new AppSettings(Seattle, Units.Metric));
        WeatherReturns(Seattle, ReportFor(Seattle));

        await _viewModel.InitializeAsync();

        Assert.Equal(Units.Metric, _viewModel.Units);
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
        Assert.Equal("12°C", _viewModel.CurrentConditions!.Temperature);
    }

    [Fact]
    public async Task Initialize_WithNoSavedLocation_StaysEmpty()
    {
        await _viewModel.InitializeAsync();

        Assert.Equal(ViewState.Empty, _viewModel.State);
        Assert.Equal(Units.Imperial, _viewModel.Units);
        await _weatherService.DidNotReceive().GetReportAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuccessfulLoad_SavesTheLocation()
    {
        WeatherReturns(Seattle, ReportFor(Seattle));

        await Select(Seattle);

        await _settingsService.Received(1).SaveAsync(new AppSettings(Seattle, Units.Imperial), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedLoad_DoesNotSaveTheLocation()
    {
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>())
            .ThrowsAsync(new WeatherServiceException("Couldn't reach the weather service."));

        await Select(Seattle);

        await _settingsService.DidNotReceive().SaveAsync(Arg.Any<AppSettings>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PickingASearchResult_LoadsIt()
    {
        WeatherReturns(Seattle, ReportFor(Seattle));

        _search.PickResultCommand.Execute(Seattle);
        await _viewModel.SelectLocationCommand.ExecutionTask!;

        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
    }

    // ---- 6. Selecting the location already shown: only Refresh reloads it ----

    [Fact]
    public async Task SelectingTheShownLocationAgain_DoesNotCallTheService()
    {
        await LoadSeattle();

        await Select(Seattle with { }); // an equal location, like a new search result for the same place

        await _weatherService.DidNotReceive().GetReportAsync(Arg.Any<Location>(), Arg.Any<CancellationToken>());
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
    }

    [Fact]
    public async Task SelectingTheShownLocation_WhileAnotherLoads_CancelsThatLoad_AndShowsItAgain()
    {
        await LoadSeattle();
        WeatherHangsUntilCanceled(Portland);
        var portlandLoad = Select(Portland);

        await Select(Seattle);
        await portlandLoad.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        await _weatherService.DidNotReceive().GetReportAsync(Seattle, Arg.Any<CancellationToken>());
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
        Assert.Null(_viewModel.StatusMessage); // not a user cancel
        Assert.False(_viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public async Task SelectingTheShownLocation_AfterAnotherFailed_ShowsItAgain()
    {
        await LoadSeattle();
        _weatherService.GetReportAsync(Portland, Arg.Any<CancellationToken>())
            .ThrowsAsync(new WeatherServiceException("Couldn't reach the weather service."));
        await Select(Portland);

        await Select(Seattle);

        await _weatherService.DidNotReceive().GetReportAsync(Seattle, Arg.Any<CancellationToken>());
        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal(Seattle, _viewModel.SelectedLocation);
        Assert.Null(_viewModel.ErrorMessage);
    }

    [Fact]
    public async Task SelectingTheShownLocation_WhileItRefreshes_LetsTheRefreshFinish()
    {
        await LoadSeattle();
        var refreshedReport = new TaskCompletionSource<WeatherReport>();
        _weatherService.GetReportAsync(Seattle, Arg.Any<CancellationToken>()).Returns(refreshedReport.Task);
        var refresh = _viewModel.RefreshCommand.ExecuteAsync(null);

        await Select(Seattle);
        refreshedReport.SetResult(ReportFor(Seattle, temperature: 15));
        await refresh;

        Assert.Equal(ViewState.Loaded, _viewModel.State);
        Assert.Equal("59°F", _viewModel.CurrentConditions!.Temperature);
    }

    [Fact]
    public async Task Refresh_ReloadsTheShownLocation_EvenThoughSelectingItAgainDoesNot()
    {
        await LoadSeattle();
        WeatherReturns(Seattle, ReportFor(Seattle, temperature: 15));

        await _viewModel.RefreshCommand.ExecuteAsync(null);

        await _weatherService.Received(1).GetReportAsync(Seattle, Arg.Any<CancellationToken>());
        Assert.Equal("59°F", _viewModel.CurrentConditions!.Temperature);
    }
}

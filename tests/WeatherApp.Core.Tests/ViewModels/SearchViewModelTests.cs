using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WeatherApp.Core.Models;
using WeatherApp.Core.Services;
using WeatherApp.Core.ViewModels;

namespace WeatherApp.Core.Tests.ViewModels;

public class SearchViewModelTests
{
    private static readonly Location SeattleWashington = new("Seattle", "Washington", "United States", 47.60621, -122.33207);
    private static readonly Location SeattleJalisco = new("Seattle", "Jalisco", "Mexico", 20.71951, -103.37311);
    private static readonly Location Portland = new("Portland", "Oregon", "United States", 45.52345, -122.67621);

    private readonly IGeocodingService _geocodingService = Substitute.For<IGeocodingService>();

    private SearchViewModel CreateViewModel(string searchText = "Seattle") =>
        new(_geocodingService) { SearchText = searchText };

    private void GeocodingReturns(string query, params Location[] places) =>
        _geocodingService.SearchAsync(query, Arg.Any<CancellationToken>()).Returns(places);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void SearchCommand_BlankText_CannotExecute(string blank)
    {
        var viewModel = CreateViewModel(blank);

        Assert.False(viewModel.SearchCommand.CanExecute(null));
    }

    [Fact]
    public void SearchCommand_WithText_CanExecute()
    {
        Assert.True(CreateViewModel("Seattle").SearchCommand.CanExecute(null));
    }

    [Fact]
    public void SearchText_Changing_RaisesSearchCommandCanExecuteChanged()
    {
        var viewModel = CreateViewModel("");
        var raised = false;
        viewModel.SearchCommand.CanExecuteChanged += (_, _) => raised = true;

        viewModel.SearchText = "Seattle";

        Assert.True(raised);
    }

    [Fact]
    public async Task Search_ShowsResultsInOrder()
    {
        GeocodingReturns("Seattle", SeattleWashington, SeattleJalisco);
        var viewModel = CreateViewModel("Seattle");

        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal([SeattleWashington, SeattleJalisco], viewModel.Results);
        Assert.Null(viewModel.StatusMessage);
    }

    [Fact]
    public async Task Search_ReplacesThePreviousResults()
    {
        GeocodingReturns("Seattle", SeattleWashington, SeattleJalisco);
        GeocodingReturns("Portland", Portland);
        var viewModel = CreateViewModel("Seattle");
        await viewModel.SearchCommand.ExecuteAsync(null);

        viewModel.SearchText = "Portland";
        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Equal([Portland], viewModel.Results);
    }

    [Fact]
    public async Task Search_NoMatches_SaysSo()
    {
        GeocodingReturns("Qzxqzxqzx");
        var viewModel = CreateViewModel("Qzxqzxqzx");

        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Results);
        Assert.Equal("No places found for \"Qzxqzxqzx\".", viewModel.StatusMessage);
    }

    [Fact]
    public async Task Search_ServiceFails_ShowsItsMessage()
    {
        _geocodingService.SearchAsync("Seattle", Arg.Any<CancellationToken>())
            .ThrowsAsync(new WeatherServiceException("Couldn't reach the weather service."));
        var viewModel = CreateViewModel("Seattle");

        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Results);
        Assert.Equal("Couldn't reach the weather service.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task Search_AfterAFailure_ClearsTheMessage()
    {
        _geocodingService.SearchAsync("Seattle", Arg.Any<CancellationToken>())
            .ThrowsAsync(new WeatherServiceException("Couldn't reach the weather service."));
        GeocodingReturns("Portland", Portland);
        var viewModel = CreateViewModel("Seattle");
        await viewModel.SearchCommand.ExecuteAsync(null);

        viewModel.SearchText = "Portland";
        await viewModel.SearchCommand.ExecuteAsync(null);

        Assert.Null(viewModel.StatusMessage);
        Assert.Equal([Portland], viewModel.Results);
    }

    [Fact]
    public async Task SearchCancel_StopsTheSearch_WithNoMessage()
    {
        // The service waits until the search is canceled, like a slow network.
        _geocodingService.SearchAsync("Seattle", Arg.Any<CancellationToken>())
            .Returns(call => WaitUntilCanceled(call.Arg<CancellationToken>()));
        var viewModel = CreateViewModel("Seattle");

        var search = viewModel.SearchCommand.ExecuteAsync(null);
        Assert.True(viewModel.SearchCancelCommand.CanExecute(null));
        viewModel.SearchCancelCommand.Execute(null);
        await search;

        Assert.False(viewModel.SearchCommand.IsRunning);
        Assert.Empty(viewModel.Results);
        Assert.Null(viewModel.StatusMessage);
    }

    [Fact]
    public void SelectingAResult_OnlyHighlightsIt()
    {
        // Moving through the list with the arrow keys changes the selection; it mustn't load each place.
        var viewModel = CreateViewModel();
        var raised = false;
        viewModel.LocationSelected += (_, _) => raised = true;

        viewModel.SelectedResult = SeattleWashington;
        viewModel.SelectedResult = SeattleJalisco;
        viewModel.SelectedResult = null;

        Assert.False(raised);
    }

    [Fact]
    public void PickingAResult_RaisesLocationSelected_AndSelectsIt()
    {
        var viewModel = CreateViewModel();
        Location? picked = null;
        viewModel.LocationSelected += (_, location) => picked = location;

        viewModel.PickResultCommand.Execute(SeattleJalisco);

        Assert.Equal(SeattleJalisco, picked);
        Assert.Equal(SeattleJalisco, viewModel.SelectedResult);
    }

    [Fact]
    public void PickResult_WithNothingSelected_DoesNothing()
    {
        // Enter in the list before any result is highlighted passes null.
        var viewModel = CreateViewModel();
        var raised = false;
        viewModel.LocationSelected += (_, _) => raised = true;

        Assert.False(viewModel.PickResultCommand.CanExecute(null));
        Assert.True(viewModel.PickResultCommand.CanExecute(SeattleWashington));

        viewModel.PickResultCommand.Execute(null); // Execute doesn't check CanExecute itself
        Assert.False(raised);
    }

    [Fact]
    public void PickingTheSameResultAgain_RaisesLocationSelectedAgain()
    {
        // For example after canceling its load: picking it again must load it again.
        var viewModel = CreateViewModel();
        var pickCount = 0;
        viewModel.LocationSelected += (_, _) => pickCount++;

        viewModel.PickResultCommand.Execute(SeattleWashington);
        viewModel.PickResultCommand.Execute(SeattleWashington);

        Assert.Equal(2, pickCount);
    }

    private static async Task<IReadOnlyList<Location>> WaitUntilCanceled(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new UnreachableException();
    }
}

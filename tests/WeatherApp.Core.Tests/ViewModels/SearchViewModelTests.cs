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
    public void SelectingAResult_RaisesLocationSelected()
    {
        var viewModel = CreateViewModel();
        Location? selected = null;
        viewModel.LocationSelected += (_, location) => selected = location;

        viewModel.SelectedResult = SeattleJalisco;

        Assert.Equal(SeattleJalisco, selected);
    }

    [Fact]
    public void ClearingTheSelection_DoesNotRaiseLocationSelected()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedResult = SeattleWashington;
        var raised = false;
        viewModel.LocationSelected += (_, _) => raised = true;

        viewModel.SelectedResult = null;

        Assert.False(raised);
    }

    private static async Task<IReadOnlyList<Location>> WaitUntilCanceled(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new UnreachableException();
    }
}

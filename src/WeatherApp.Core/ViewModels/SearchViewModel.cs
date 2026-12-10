using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using WeatherApp.Core.Models;
using WeatherApp.Core.Services;

namespace WeatherApp.Core.ViewModels;

/// <summary>The city search panel (design §4.4).</summary>
public sealed partial class SearchViewModel : ObservableObject
{
    private readonly IGeocodingService _geocodingService;

    public SearchViewModel(IGeocodingService geocodingService)
    {
        _geocodingService = geocodingService;
        SearchText = "";
    }

    /// <summary>Raised each time the user picks a place from the results, even the same one again.</summary>
    public event EventHandler<Location>? LocationSelected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string SearchText { get; set; }

    /// <summary>The highlighted result. Selecting one doesn't pick it, so the arrow keys can move through the list.</summary>
    [ObservableProperty]
    public partial Location? SelectedResult { get; set; }

    /// <summary>"No places found" or an error; null when there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    public ObservableCollection<Location> Results { get; } = [];

    /// <summary>Picks a result (click or Enter in the list).</summary>
    [RelayCommand(CanExecute = nameof(CanPickResult))]
    private void PickResult(Location? location)
    {
        if (location is null)
        {
            return;
        }

        SelectedResult = location;
        LocationSelected?.Invoke(this, location);
    }

    private static bool CanPickResult(Location? location) => location is not null;

    private bool CanSearch() => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>
    /// Generates <c>SearchCommand</c>, and <c>SearchCancelCommand</c> to stop it (design §4.6).
    /// While a search runs, <c>SearchCommand</c> can't run again.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSearch), IncludeCancelCommand = true)]
    private async Task SearchAsync(CancellationToken ct)
    {
        var query = SearchText;
        StatusMessage = null;
        Results.Clear();

        try
        {
            var places = await _geocodingService.SearchAsync(query, ct);
            foreach (var place in places)
            {
                Results.Add(place);
            }

            if (Results.Count == 0)
            {
                StatusMessage = $"No places found for \"{query.Trim()}\".";
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The user stopped the search; there is nothing to report.
        }
        catch (WeatherServiceException ex)
        {
            StatusMessage = ex.Message;
        }
    }
}

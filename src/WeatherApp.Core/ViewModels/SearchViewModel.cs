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

    /// <summary>Raised when the user picks a place from the results.</summary>
    public event EventHandler<Location>? LocationSelected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    public partial string SearchText { get; set; }

    [ObservableProperty]
    public partial Location? SelectedResult { get; set; }

    /// <summary>"No places found" or an error; null when there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    public ObservableCollection<Location> Results { get; } = [];

    partial void OnSelectedResultChanged(Location? value)
    {
        if (value is not null)
        {
            LocationSelected?.Invoke(this, value);
        }
    }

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

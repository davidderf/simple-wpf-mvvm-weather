namespace WeatherApp.Core.ViewModels;

/// <summary>What the weather panel shows (design §4.5).</summary>
public enum ViewState
{
    /// <summary>No location yet: "Search for a city to see the weather".</summary>
    Empty,

    /// <summary>A forecast is loading; any previous data stays visible, dimmed.</summary>
    Loading,

    /// <summary>Current conditions and the forecast.</summary>
    Loaded,

    /// <summary>The load failed: the message and a Retry button.</summary>
    Error,
}

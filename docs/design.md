# simple-wpf-mvvm-weather-ai-assisted: Design

**Status:** Approved. Implementation follows [implementation-plan.md](implementation-plan.md).

A small WPF desktop app that shows current conditions and a 7-day forecast for any city. It exists to demonstrate clean WPF + MVVM on modern .NET and will be published on GitHub as `simple-wpf-mvvm-weather-ai-assisted`.

---

## 1. Goals

A portfolio-quality sample that a reviewer can clone, build and run in under a minute, and that shows:

- MVVM done properly: ViewModels with no WPF references, no logic in code-behind
- Async loading with loading, error and empty states, plus user-controlled cancellation
- Dependency injection with the .NET Generic Host
- A typed, resilient HTTP client (automatic retries) against a real public API
- Settings that persist between runs
- Unit-tested ViewModels and services
- CI on GitHub Actions

It should stay **small**: something a reader can understand in about 15 minutes.

## 2. Scope

### MVP features

1. **City search**: type a city name, press Enter or Search, and pick from the matches (name, region, country).
2. **Current conditions**: temperature, feels-like, description and icon, humidity, wind speed.
3. **7-day forecast**: one card per day with day name, icon, high/low and chance of rain.
4. **Unit toggle**: °C / °F (with km/h / mph to match).
5. **Refresh**: reload the selected location.
6. **Clear UI states**: empty, loading, loaded and error, with a Retry button in the error state.
7. **Cancel button**: the user can cancel a search or forecast load that is taking too long. A new selection also cancels a load that is still running.
8. **Automatic retries**: transient HTTP failures are retried with exponential backoff before an error is shown.
9. **Settings persistence**: the last location and unit choice are saved to `%LocalAppData%\WeatherApp\settings.json`. At startup they are restored and the forecast loads automatically.

### Stretch (not in v1)

- Hourly temperature chart for the next 24 hours
- Favorite locations
- Search-as-you-type with debounce

### Out of scope

Maps, radar, alerts, localization, installer/MSIX packaging, and any server-side component.

## 3. Key decisions

| #   | Decision                                                              | Rationale                                                                                                                                   |
| --- | --------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| D1  | **Open-Meteo** as weather and geocoding provider                      | Free and needs no API key, so the repo clones and runs with no sign-up and no secrets to manage.                                            |
| D2  | **.NET 10** (LTS)                                                     | Current LTS; its WPF Fluent theme is fully supported.                                                                                       |
| D3  | **CommunityToolkit.Mvvm**                                             | Industry standard. Source generators (`[ObservableProperty]`, `[RelayCommand]`) remove `INotifyPropertyChanged` and command boilerplate.    |
| D4  | **ViewModels in a non-WPF `Core` project** (`net10.0`)                | The compiler stops ViewModels from referencing WPF, and the tests need no WPF.                                                              |
| D5  | **Single window, no navigation framework**                            | Keeps the sample small; Prism-style navigation would be overkill.                                                                           |
| D6  | **Units converted locally**; data is always fetched in metric         | Switching °C/°F is instant and makes no network request, so it works offline and during a load. A small rounding drift is acceptable.       |
| D7  | **Microsoft.Extensions.Http.Resilience** standard handler for retries | The supported, Polly-based way to add retry, timeout and circuit breaker to `IHttpClientFactory` clients, with no hand-written retry loops. |
| D8  | **Built-in WPF Fluent theme**, `ThemeMode="System"`                   | Modern Windows 11 look and automatic light/dark mode with almost no XAML.                                                                   |
| D9  | **Settings saved to a JSON file** in `%LocalAppData%`                 | Simple, visible and testable; no registry and no extra dependency.                                                                          |
| D10 | **xUnit + NSubstitute** for tests                                     | Common, simple and well documented.                                                                                                         |
| D11 | **MIT license**                                                       | Standard for samples.                                                                                                                       |

## 4. Architecture

### 4.1 Tech stack

| Concern      | Choice                                                                                           |
| ------------ | ------------------------------------------------------------------------------------------------ |
| Runtime / UI | .NET 10, WPF (`net10.0-windows`)                                                                 |
| MVVM         | CommunityToolkit.Mvvm                                                                            |
| DI / hosting | Microsoft.Extensions.Hosting                                                                     |
| HTTP         | `IHttpClientFactory` typed clients, `System.Net.Http.Json`, Microsoft.Extensions.Http.Resilience |
| JSON         | System.Text.Json                                                                                 |
| Tests        | xUnit v3 on Microsoft Testing Platform, NSubstitute                                              |

### 4.2 Solution layout

```
simple-wpf-mvvm-weather-ai-assisted/
├─ WeatherApp.slnx
├─ Directory.Build.props        Nullable, ImplicitUsings, TreatWarningsAsErrors, LangVersion
├─ Directory.Packages.props     Central NuGet package versions
├─ global.json                  .NET 10 SDK pin; selects Microsoft Testing Platform for dotnet test
├─ src/
│  ├─ WeatherApp.Core/          net10.0 (no WPF reference)
│  │  ├─ Models/                 Location, CurrentWeather, DailyForecast, WeatherReport, WeatherCondition, Units, UnitConverter, AppSettings
│  │  ├─ Services/               IWeatherService, IGeocodingService, ISettingsService, WeatherServiceException
│  │  ├─ OpenMeteo/              API clients, DTOs, mapping, WMO code mapper, AddOpenMeteoClients() DI extension
│  │  ├─ Settings/               JsonSettingsService
│  │  └─ ViewModels/             MainViewModel, SearchViewModel, CurrentConditionsViewModel, DayForecastViewModel, ViewState, DisplayFormat
│  └─ WeatherApp/               net10.0-windows (WPF executable)
│     ├─ App.xaml(.cs)           Host setup, DI, startup/shutdown
│     ├─ MainWindow.xaml(.cs)    Header, footer, and the two views
│     ├─ Views/                  SearchView, WeatherView
│     ├─ Converters/             condition → weather symbol, null → Visibility
│     ├─ Behaviors/              IgnoreRightClick (only a left click selects a search result)
│     └─ Resources/              Styles, sizes, fonts, converters
├─ tests/
│  └─ WeatherApp.Core.Tests/    net10.0
├─ docs/
└─ .github/workflows/build.yml
```

### 4.3 Layers

```
 WPF Views (XAML) ──binds to──▶ ViewModels ──calls──▶ Service interfaces
        │                                                   ▲
        └── App.xaml.cs wires everything with DI ───────────┤
                                                            │
                         Open-Meteo clients (+ resilience), JSON settings store
```

- **Views** contain only XAML and `InitializeComponent()`.
- **ViewModels** expose state as bindable properties and actions as commands. They depend only on interfaces.
- **Services** wrap HTTP and file I/O and return domain models, never DTOs.
- **Models** are immutable `record` types.

### 4.4 ViewModels

| ViewModel                    | Responsibility                                                                                                                                                                                                   |
| ---------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `MainViewModel`              | Root of the window. Owns `Search`, `SelectedLocation` and `LocationName` (the location's `FullName`, for example "Seattle, Washington, United States"), `Units`, `State`, `ErrorMessage`, `StatusMessage` ("Request canceled"), `LastUpdated` (local time, from an injected `TimeProvider`), `CurrentConditions` and `Forecast`. Commands: `SelectLocation` (no request if the location is already shown, §4.5), `Refresh`, `Retry` (only in Error), `Cancel` (only while loading), `ToggleUnits`. `InitializeAsync()` restores the settings at startup. |
| `SearchViewModel`            | `SearchText`, `SearchCommand` (async, cancelable; disabled while the text is blank), `Results`, `SelectedResult` (the highlighted result only, so the arrow keys can move through the list without loading each place), `PickResultCommand` (a click or Enter on a result), `StatusMessage` ("No places found for "…"." or the service's error message; nothing after a cancel). Picking selects the result and raises `LocationSelected`, every time, so a result whose load was canceled can be picked again. |
| `CurrentConditionsViewModel` | Current weather as display text in the selected units: temperature ("54°F"), feels-like ("50°"), humidity ("81%"), wind ("9 mph"), description, condition and day/night.                                          |
| `DayForecastViewModel`       | One per forecast day: day name ("Today" for the location's current date, otherwise "Thu"), high and low ("55°"), chance of rain ("80%", or nothing if missing) and condition.                                    |

Numbers are rounded half away from zero (24.5 → 25), and a value that rounds to zero never shows as "-0" (`DisplayFormat`).

**Unit toggle:** `MainViewModel` keeps the last `WeatherReport` (always metric). `ToggleUnits` rebuilds the display ViewModels from that report using `UnitConverter` and saves the settings. It makes no network request. If a load is in progress, the toggle does not cancel it; the new report is shown in the newly selected units when it arrives.

`SearchViewModel` tells `MainViewModel` about a selection through a plain .NET event, which is simple and easy to read. The toolkit's `IMessenger` is unnecessary at this size. The event handler runs `SelectLocationCommand`, so the load is a command that tests can await, rather than an `async void` handler.

### 4.5 View state

`MainViewModel.State` is an enum that drives the right-hand panel:

```
           select location / refresh / startup with saved location
  Empty ───────────────────────────────▶ Loading ──success──▶ Loaded
    ▲                                    │   │                  │
    │      cancel (no previous data)     │   └──failure──▶ Error ──Retry──▶ Loading
    └────────────────────────────────────┘
           cancel (previous data exists) ──▶ Loaded (previous data kept)
```

- While `Loading`, the previous report (if any) stays visible but dimmed.
- **Cancel** returns to the previous data and its location, or to Empty with no location if there is none. A short status note says "Request canceled". A load replaced by a new selection or refresh is canceled quietly: no note and no change of state, even briefly.
- **Selecting the location already shown** makes no request: only **Refresh** reloads it. "Shown" means the last report that loaded successfully. Selecting it while another place is loading cancels that load quietly; selecting it from another place's error shows its report again. A refresh of it that is still running is left to finish.
- **Retry** (the manual button in the Error state) is separate from the automatic retry policy (§5.5). It is only shown after automatic retries have failed.

### 4.6 Async and cancellation

Two techniques are used, each where it fits, so the sample shows both:

- **Forecast load:** `MainViewModel` owns a `CancellationTokenSource` for the current load.
  - Starting a new load (new selection or refresh) cancels the previous one first. Toggling units does not start a load.
  - `CancelCommand` cancels it. Its `CanExecute` is true only while loading.
  - The token flows through the service into `HttpClient` and the resilience pipeline, so a cancel also stops any pending retry delay immediately.
- **Search:** `[RelayCommand(IncludeCancelCommand = true)]` generates `SearchCancelCommand`. While a search runs, the Search button becomes a Cancel button.

Telling cancellation apart from failure:

| Exception                                             | Meaning                                       | Handling                                                   |
| ----------------------------------------------------- | --------------------------------------------- | ---------------------------------------------------------- |
| `OperationCanceledException` with our token canceled | User cancel or superseded load                | User cancel → revert state as in §4.5; superseded → ignore |
| `WeatherServiceException`                             | Real failure, including timeout after retries | Error state + message                                      |

ViewModel awaits resume on the UI thread (no `ConfigureAwait(false)`). Service code uses `ConfigureAwait(false)`.

### 4.7 Error handling

The Open-Meteo clients turn every failure into a `WeatherServiceException` whose message is written for the user. The original exception is kept as `InnerException`.

| Failure | Message |
| ------- | ------- |
| Network error or HTTP error status (`HttpRequestException`), or the circuit breaker is open (`BrokenCircuitException`) | "Couldn't reach the weather service. Check your connection and try again." |
| Timeout: the resilience pipeline's attempt or total timeout (`TimeoutRejectedException`), or `HttpClient`'s own timeout | "The weather service took too long to respond. Try again." |
| Unreadable response: malformed JSON, missing required fields, daily arrays of different lengths | "The weather service sent data the app couldn't read. Try again later." |

Cancellation through the caller's token is **not** wrapped. It stays an `OperationCanceledException`, so the ViewModels can tell a cancel from a failure (§4.6).

### 4.8 Startup and DI

`App.xaml` has no `StartupUri` and sets `ThemeMode="System"`. `App.OnStartup`:

1. Builds a Generic Host and registers:
   - `services.AddOpenMeteoClients()`: typed clients plus the resilience handler, defined in Core so the tests can reuse it
   - `ISettingsService` → `JsonSettingsService` at `JsonSettingsService.DefaultFilePath` (singleton)
   - `TimeProvider.System`, for the last-updated time
   - ViewModels and `MainWindow` (singletons)
2. Shows `MainWindow` with `DataContext = MainViewModel`, set in `App` so the window's code-behind stays at `InitializeComponent()`.
3. Calls `MainViewModel.InitializeAsync()`, which restores settings and loads the saved location if there is one.

`OnExit` waits for any settings save still running (§6), then stops the host and disposes it. Each wait is limited to 5 seconds.

## 5. Weather API (Open-Meteo)

Data is licensed CC BY 4.0. The app footer and the README show "Weather data by Open-Meteo.com".

### 5.1 Geocoding

```
GET https://geocoding-api.open-meteo.com/v1/search?name={query}&count=10&language=en&format=json
```

Fields used from `results[]`: `name`, `latitude`, `longitude`, `country`, `admin1`. If nothing matches, the `results` property is missing, so the code treats it as an empty list. `admin1` and `country` can also be missing (for example, places in Antarctica), so `Region` and `Country` are nullable. The query is trimmed, and a blank query returns an empty list without calling the API.

### 5.2 Forecast

```
GET https://api.open-meteo.com/v1/forecast
    ?latitude={lat}&longitude={lon}
    &current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,is_day
    &daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max
    &timezone=auto&forecast_days=7
```

No unit parameters are sent, so the API returns its defaults: °C and km/h. Conversion to °F and mph happens locally (D6).

The `daily` block comes back as parallel arrays. The mapper zips them into a list of `DailyForecast` records.

### 5.3 Domain models (draft)

```
record Location(string Name, string? Region, string? Country, double Latitude, double Longitude)
{ string FullName; string? RegionAndCountry; }                    // display names, leaving out missing parts; not saved
record CurrentWeather(double Temperature, double FeelsLike, int Humidity, double WindSpeed,
                      WeatherCondition Condition, string Description, bool IsDay, DateTimeOffset ObservedAt)
record DailyForecast(DateOnly Date, double High, double Low, int? PrecipitationChance,
                     WeatherCondition Condition)
record WeatherReport(Location Location, CurrentWeather Current,
                     IReadOnlyList<DailyForecast> Daily)          // always metric: °C, km/h
record AppSettings(Location? LastLocation, Units Units)
enum   Units { Metric, Imperial }
static class UnitConverter                                         // pure functions, display only
{ double Temperature(double celsius, Units u); double WindSpeed(double kmh, Units u); }
```

Models always hold metric values. Conversion happens only when building the display ViewModels, from the unrounded API value, and rounding happens last, so the error stays below one displayed unit.

### 5.4 Service interfaces (draft)

```
interface IGeocodingService { Task<IReadOnlyList<Location>> SearchAsync(string query, CancellationToken ct); }
interface IWeatherService   { Task<WeatherReport> GetReportAsync(Location location, CancellationToken ct); }
interface ISettingsService  { AppSettings Load(); Task SaveAsync(AppSettings settings, CancellationToken ct);
                              Task WaitForPendingSavesAsync(); }
```

WMO weather codes (0 clear, 1–2 partly cloudy, 3 cloudy, 45/48 fog, 51–67 drizzle/rain, 71–77 and 85/86 snow, 80–82 showers, 95–99 thunderstorm) map to a `WeatherCondition` enum plus a description in Core (`WmoCodeMapper`). Any other code maps to `Unknown`. The WPF layer maps the condition (and `IsDay`) to an icon.

### 5.5 HTTP and retry policy

Both typed clients use `AddStandardResilienceHandler()`, configured as follows:

| Setting             | Value                                                       | Notes                                                                  |
| ------------------- | ----------------------------------------------------------- | ---------------------------------------------------------------------- |
| Retry attempts      | 3                                                           | Exponential backoff with jitter, starting at 1 s; honors `Retry-After` |
| Retried on          | HTTP 408, 429, 5xx, `HttpRequestException`, attempt timeout | 4xx client errors (e.g. 400) are **not** retried                       |
| Per-attempt timeout | 10 s                                                        |                                                                        |
| Total timeout       | 30 s                                                        | The user can cancel sooner with the Cancel button                      |
| Circuit breaker     | Library defaults                                            | Stops hammering the API if it is down                                  |

These values are set in `OpenMeteoServiceCollectionExtensions.ConfigureResilience()`. The User-Agent header is `simple-wpf-mvvm-weather`, which names the app only. `AddOpenMeteoClients()` takes an optional callback that runs after `ConfigureResilience()`, so tests can override values, such as setting the retry delay to zero.

## 6. Settings persistence

- `JsonSettingsService` reads and writes `AppSettings` at `%LocalAppData%\WeatherApp\settings.json` (`JsonSettingsService.DefaultFilePath`). The path is passed to the constructor, so tests use a temp folder.
- The file is indented JSON with units written as text (`"units": "Imperial"`), so it is easy to read.
- A missing, locked or unreadable file falls back to `AppSettings.Default`: no location, imperial units (the app is written for a US audience). Unreadable includes malformed JSON, the wrong shape, an unknown unit name, a unit given as a number, and a location with a missing name. Loading never throws.
- Writes go to a temp file that then replaces the original, so a crash or failure mid-write cannot corrupt the settings. Any leftover temp file is deleted.
- Saving is best effort: a disk error (for example, the file is locked) is not thrown and leaves the previous file as it was, because losing a setting must never break the app. Cancellation is still thrown as `OperationCanceledException`.
- Saves run one at a time, in the order they were started, so two quick unit switches can't collide on the temp file or leave the older units saved. `WaitForPendingSavesAsync()` completes once every save started so far has finished; the app calls it at exit. Saves never need the UI thread to finish, so that wait can't deadlock.
- Settings are saved when a location's forecast loads successfully and when the units change. A canceled or failed load does not change the saved location, so the app reopens on the last location that worked.

## 7. UI

### 7.1 Layout (single window, about 900 × 600 px, resizable)

```
┌─────────────────────────────────────────────────────────────────────┐
│  Weather                                         [°C | °F]  [⟳]    │
├─────────────────────┬───────────────────────────────────────────────┤
│ [ Search city… ][🔍] │  Seattle, Washington, United States         │
│                     │     ☁  54°F        Feels like 50°            │
│  Seattle            │        Overcast    Humidity 81%  Wind 9 mph   │
│  Washington, US     │                                               │
│ ──────────────────  │  ┌────┐┌────┐┌────┐┌────┐┌────┐┌────┐┌────┐   │
│  Seattle            │  │Tdy ││Thu ││Fri ││Sat ││Sun ││Mon ││Tue │   │
│  Pennsylvania, US   │  │ 🌧 ││ ☁  ││ ☀ ││    ││    ││    ││    │   │
│                     │  │55° ││52° ││57° ││    ││    ││    ││    │   │
│                     │  │46° ││45° ││43° ││    ││    ││    ││    │   │
│                     │  │80% ││40% ││ 5% ││    ││    ││    ││    │   │
│                     │  └────┘└────┘└────┘└────┘└────┘└────┘└────┘   │
├─────────────────────┴───────────────────────────────────────────────┤
│  Weather data by Open-Meteo.com                    Updated 12:45 PM │
└─────────────────────────────────────────────────────────────────────┘

Loading (overlays the right panel, previous data dimmed beneath):
        ◌  Loading weather for Seattle…      [ Cancel ]
```

### 7.2 Right-panel states

| State   | Shows                                                              |
| ------- | ------------------------------------------------------------------ |
| Empty   | "Search for a city to see the weather"                             |
| Loading | Progress bar + **Cancel** button; previous data dimmed if present |
| Loaded  | Current conditions + forecast cards                                |
| Error   | Message + **Retry** button                                         |

Implemented with a `ContentControl` and `DataTrigger`s on `State`, with no third-party libraries. WPF has no progress ring control, so Loading uses an indeterminate `ProgressBar`.

### 7.3 Styling

- WPF Fluent theme, following the Windows light/dark setting.
- Weather icons are the Unicode weather symbols (☀ ⛅ ☁ 🌫 🌧 🌦 🌨 ⛈, and 🌙 for a clear night) in `Segoe UI Symbol`, which ships with Windows and draws them in one color, so they follow the theme. A converter picks the symbol from the condition and `IsDay`. `Segoe Fluent Icons` has no rain, snow, fog or moon glyphs, so it is used only for the search and refresh buttons (falling back to `Segoe MDL2 Assets`). No image files.
- Shared sizes and styles live in `Resources/` dictionaries. Views contain no hard-coded colors.

### 7.4 WPF practices demonstrated

- Commands for every action, including Enter-to-search through a `KeyBinding`; code-behind holds only `InitializeComponent()`
- `StringFormat` for temperatures and percentages; value converters
- `DataTemplate`s for forecast cards and search results
- `d:DataContext` design-time types, so the XAML designer and IntelliSense know each view's bindings
- Accessibility: `AutomationProperties.Name` on icon-only buttons, icons and search results; full keyboard navigation (the arrow keys move through the results, Enter picks one); Escape stops a search

## 8. Testing and CI

### 8.1 Unit tests (`tests/WeatherApp.Core.Tests`, no WPF, no network)

| Area              | Approach                                                            | Key cases                                                                                                                                                                                                                     |
| ----------------- | ------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `MainViewModel`   | NSubstitute fakes                                                   | Load → Loading → Loaded with the last-updated time; previous data stays visible while loading; failure → Error; Retry and Refresh reload, each enabled only when it applies; **Cancel** reverts to previous data or Empty; a new selection cancels the previous load with no cancel note, even briefly; unit toggle updates the display and saves settings **without calling the service**; a toggle during a load doesn't cancel it; startup restores units and the saved location; only successful loads save the location; picking a search result loads it; selecting the shown location makes no request, also while another place loads (canceled quietly) or after another place failed; a running refresh of it is left to finish; Refresh still reloads it |
| `SearchViewModel` | NSubstitute fakes                                                   | Blank text disables Search; typing re-evaluates it; results populate and replace earlier ones; no matches and failures show a message, cleared by the next search; **search cancel** works with no message; selecting a result only highlights it; picking raises the event and selects the result, again for the same result; picking with nothing selected does nothing |
| API clients       | Fake `HttpMessageHandler` + saved JSON responses                    | Request URLs (no unit parameters; coordinates the same in every culture); forecast parsing and daily zip; geocoding with no `results`; errors wrapped in `WeatherServiceException`; caller cancellation not wrapped           |
| **Retry policy**  | `AddOpenMeteoClients()` with a fake primary handler and zero delays | The configured policy values; each transient status (408, 429, 500, 502, 503, 504) and a network error is retried, then succeeds; 400 is not retried; gives up after 3 retries; attempt and total timeouts; canceling stops retrying |
| WMO mapping       | Plain tests                                                         | Every code group; unknown code → `Unknown`                                                                                                                                                                                    |
| `Location` names  | Plain tests                                                         | `FullName` and `RegionAndCountry` leave out missing or empty parts; `RegionAndCountry` is null when both are missing |
| Unit conversion   | Plain tests                                                         | 0 °C → 32 °F, 100 °C → 212 °F, −40 → −40; km/h → mph; Metric returns the value unchanged                                                                                                                                      |
| Settings          | Temp directory                                                      | Default path; round-trip with and without a location; readable JSON; missing or unreadable file → defaults; a locked file isn't overwritten and doesn't throw; a write failing part-way keeps the previous file; cancel throws; the location's display names aren't saved; overlapping saves leave the last settings and no temp file; waiting for pending saves; a save started on a blocked UI thread still finishes |

The JSON fixtures are real Open-Meteo responses, captured once and saved in the test project.

There are no UI automation tests. The ViewModel tests cover the behavior, and UI tests would add cost and fragility.

### 8.2 CI

`.github/workflows/build.yml` runs on pushes and pull requests to `main`, on `windows-latest`: set up .NET from `global.json` (the newest 10.0 SDK, as `rollForward: latestFeature` allows) → restore → build (Release) → test. It has read-only access to the repository. The README shows a build badge.

### 8.3 Repo extras

Root `README.md` (build badge, screenshot, features, how to run, architecture summary linking to this doc, how the project was made, Open-Meteo credit, license), `.gitignore`, `.editorconfig`, `Directory.Build.props`, MIT `LICENSE`.

## 9. Development process

1. Approve this design.
2. Write a step-by-step implementation plan in `docs/implementation-plan.md` and approve it.
3. Implement one step at a time, with **one commit per step** on a single branch (no separate PRs). Claude pauses before each commit for review.
4. All Core code is written with **test-driven development** (red → green → refactor). The plan sets out the rules and the steps where TDD doesn't apply.

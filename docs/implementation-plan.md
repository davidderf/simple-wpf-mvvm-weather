# simple-wpf-mvvm-weather-ai-assisted: Implementation Plan

**Status:** Approved.
**Based on:** [design.md](design.md) (approved). Section references like §4.6 point there.

The app is built in 12 steps, plus step 9a added during review, using **AI-assisted development** and **test-driven development** (§2). Each step is **one commit** on `main` with Software Engineer review before commit. There are no feature branches or pull requests for initial MVP. Every step leaves the solution building with all tests passing.

---

## 1. Review workflow (every step)

1. Claude implements the step, test-first where the step has testable code (§2).
2. Claude runs `dotnet build -c Release` and `dotnet test -c Release`. From step 8 on, Claude also launches the app to check it starts.
3. Claude **stops without committing** and reports:
   - the files changed
   - the **red** run: the new tests and how each one failed before the implementation
   - the **green** run: the full test results after the implementation
   - any refactoring done after green
   - anything that differs from this plan, and why
   - the documentation updates: any difference from the plan or design is corrected in `docs/` in the same commit, so the docs always match the code
   - the proposed commit message
4. Software Engineer reviews the working tree, for example with `git status`, `git diff`, VS Code's Source Control view, or by running the app.
5. Software Engineer either:
   - **approve**: Claude stages the step's files and commits with the agreed message, or
   - **request changes**: Claude makes them and reports again (back to 3).

   Approval covers only what Software Engineer has seen. Any change made after the review, including documentation, goes back for review and approval before the commit.

6. Claude never starts the next step until the current one is committed.

Commit messages use the imperative mood (`Add Open-Meteo API clients`). A short body says what the step adds. Messages have no `Co-Authored-By` trailer.

## 2. Test-driven development

All code in `WeatherApp.Core` is written test-first, in a red → green → refactor cycle:

1. **Red: write failing tests.** Write the tests for one behavior. Then add only the signatures they need (types, members, interfaces) so the tests compile. Each new member's body is `throw new NotImplementedException()`. Run the tests and confirm each new test **fails for the expected reason**. A compile error is not the red step: a test must run and fail.
2. **Green: implement.** Write the simplest code that makes the tests pass. Run the **whole** suite, not just the new tests, so nothing earlier breaks.
3. **Refactor.** Tidy names and duplication in both code and tests while everything stays green. Run the suite again.

Repeat the cycle for each behavior in the step. One step usually needs several cycles. The cycles are not committed one by one: the step's commit contains the tests and the code together. The red and green runs are shown in the step report (§1), so the review shows that tests came first.

Rules:

- No production code in Core without a failing test that requires it.
- A test that passes the first time it runs is suspect. Check that it can fail (for example by breaking the code briefly) before trusting it.
- Tests describe behavior, not implementation: they go through public members and the service interfaces, using fakes from NSubstitute and the fake `HttpMessageHandler`.
- A bug found later starts with a test that reproduces it.

**Where TDD doesn't apply.** Some steps have no unit-testable code. The design keeps WPF out of the test project and leaves out UI automation tests (§8.1). These steps are checked by build and by hand instead:

| Step   | Content                             | How it's checked                                                                                                                   |
| ------ | ----------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------- |
| 0, 1   | Repository and solution scaffolding | Build, and `dotnet test` runs                                                                                                      |
| 8      | WPF startup and DI                  | App launches and works end to end. The DI registration it calls, `AddOpenMeteoClients()`, is test-driven in step 4.                |
| 9      | XAML views, styles and converters   | Manual walkthrough of every state. Converters stay thin, and any decision logic behind them goes in Core and is test-driven there. |
| 10, 11 | CI workflow and README              | YAML validity, CI run, Markdown preview                                                                                            |

## 3. Choices made in this plan

These are implementation details the design doesn't cover. Approving the plan approves these too.

| #   | Choice                                                                                                             | Reason                                                                                                                                                                           |
| --- | ------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| P1  | `global.json` pins SDK 10.0.x (`rollForward: latestFeature`)                                                       | The build uses .NET 10 even though SDK 9 is also installed, and CI matches.                                                                                                      |
| P1a | `global.json` selects **Microsoft Testing Platform** as the `dotnet test` runner                                   | xUnit v3 4.x requires it: the .NET 10 SDK no longer runs it through VSTest. As a result the VSTest packages (`Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`) aren't used. |
| P2  | **Central package management** (`Directory.Packages.props`)                                                        | All NuGet versions live in one file. This is the norm for modern multi-project repos.                                                                                            |
| P3  | **xUnit v3** (`xunit.v3`)                                                                                          | The current xUnit line, with first-class .NET 10 support.                                                                                                                        |
| P4  | Package versions: latest stable at the time of step 1, except Microsoft.Extensions.\* stays on the latest **10.x** | 10.x matches the .NET 10 LTS runtime; 11.x goes with .NET 11. Versions are in `Directory.Packages.props`.                                                                        |
| P5  | `TimeProvider` is injected into `MainViewModel`                                                                    | The "Updated 12:45 PM" time can be tested without depending on the real clock.                                                                                                   |
| P6  | JSON test fixtures are captured from the live API with a fixed query (Seattle)                                     | Real responses, as §8.1 asks. The request carries no personal data.                                                                                                              |

## 4. Steps

In each TDD step below, **Tests first** lists the behaviors to drive out in red → green cycles, and **Implement** lists the code those tests call for.

### Step 0: Initialize the repository

- `git init`, with `main` as the default branch.
- Add `.gitignore` (Visual Studio/.NET template), `.editorconfig`, MIT `LICENSE`.
- Change the design's status line from "Draft" to "Approved".
- Commit the existing `docs/` folder (design.md and this plan).

**Check:** `git status` is clean after the commit.
**Commit:** `Initialize repository with design docs`

### Step 1: Scaffold the solution

- `WeatherApp.slnx` with three projects (§4.2):
  - `src/WeatherApp.Core`: `net10.0` class library, no WPF reference
  - `src/WeatherApp`: `net10.0-windows` WPF app that references Core, showing an empty `MainWindow`
  - `tests/WeatherApp.Core.Tests`: `net10.0` xUnit v3 project that references Core
- `Directory.Build.props`: `Nullable`, `TreatWarningsAsErrors`, `LangVersion`, `ImplicitUsings`.
- `Directory.Packages.props` with every package the later steps need, so all the versions can be reviewed at once: CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting, Microsoft.Extensions.Http.Resilience, xunit.v3, NSubstitute (P4).
- `global.json` (P1, P1a).

**Check:** build succeeds with no warnings; the app opens an empty window; `dotnet test` runs and reports "Zero tests ran" (exit code 8), since tests start in step 2.
**Commit:** `Scaffold solution with Core, WPF app and test projects`

### Step 2: Domain models, weather codes and unit conversion

- **Tests first:**
  - `WmoCodeMapper`: every WMO code group maps to its condition and description; an unknown code → `Unknown`.
  - `UnitConverter`: 0 °C → 32 °F, 100 °C → 212 °F, −40 → −40, km/h → mph, Metric returns the value unchanged.
- **Implement:**
  - `Models/`: the `WeatherCondition` and `Units` enums these tests use. The other models (§5.3) are added in the step whose tests first need them: `Location`, `CurrentWeather`, `DailyForecast` and `WeatherReport` in step 3, `AppSettings` in step 5.
  - `WmoCodeMapper` (§5.4) and `UnitConverter` (D6).

**Check:** red and green runs reported; all tests pass.
**Commit:** `Add domain models, WMO code mapping and unit conversion`

### Step 3: Open-Meteo API clients

- **Before the tests:** capture real geocoding and forecast responses as JSON fixtures in the test project (P6), plus a "no results" geocoding response.
- **Tests first** (through a fake `HttpMessageHandler` that serves the fixtures):
  - the request URLs contain the expected parameters and **no unit parameters**
  - geocoding results map to `Location`s; a response with no `results` → empty list
  - the forecast maps to a `WeatherReport`, with the `daily` arrays zipped into 7 `DailyForecast`s
  - coordinates are formatted the same in every culture (`47.6`, never `47,6`)
  - a blank query returns an empty list without calling the API
  - `HttpRequestException`, error status codes, timeouts and malformed JSON each → `WeatherServiceException` with a friendly message
  - cancellation through the caller's token stays an `OperationCanceledException`
- **Implement:**
  - models `Location`, `CurrentWeather`, `DailyForecast` and `WeatherReport` (always metric) (§5.3)
  - interfaces `IGeocodingService` and `IWeatherService`, plus `WeatherServiceException` (§5.4, §4.7)
  - `OpenMeteo/`: DTOs, `OpenMeteoGeocodingClient`, `OpenMeteoWeatherClient` and the mapping (§5.1, §5.2)

**Check:** red and green runs reported; all tests pass.
**Commit:** `Add Open-Meteo geocoding and forecast clients`

### Step 4: HTTP registration and retry policy

- **Tests first** (build a service collection, call `AddOpenMeteoClients()` with zero retry delays, and swap in a fake primary handler):
  - both services resolve from the container, with the right base addresses and a `User-Agent` naming only the app
  - 503 then 200 → succeeds
  - 400 → not retried
  - 503 every time → gives up after 3 retries with `WeatherServiceException`
  - canceling during a retry → stops at once
  - `ConfigureResilience()` sets the §5.5 values (checked directly, so tests don't wait on real delays)
  - each transient status (408, 429, 500, 502, 503, 504) and a network error → retried
  - every attempt timing out → retried, then the timeout message; the total timeout stops the request quickly
  - the pipeline's `TimeoutRejectedException` and `BrokenCircuitException` → the timeout and connection messages
- **Implement:** the `AddOpenMeteoClients()` DI extension, with `AddStandardResilienceHandler()` configured as in §5.5 (3 retries, exponential backoff with jitter, 10 s per attempt, 30 s total, 4xx not retried), and options that tests can override. The tests need the `Microsoft.Extensions.DependencyInjection` package for a real container.

**Check:** red and green runs reported; all tests pass and finish quickly (no real delays).
**Commit:** `Add resilient HTTP client registration with retry policy`

### Step 5: Settings persistence

- **Tests first** (in a temp directory): the default path is in `%LocalAppData%`; save then load round-trips, with and without a location; the file is readable JSON with units as text; missing file → defaults; each kind of unreadable file → defaults; a locked file is left intact and the save doesn't throw; a write that fails part-way leaves the previous file intact and no temp file; a canceled save throws and leaves the previous file intact.
- **Implement:** the `AppSettings` model (§5.3), `ISettingsService` and `JsonSettingsService` (§6), with an injectable path and an atomic write through a temp file.

**Check:** red and green runs reported; all tests pass.
**Commit:** `Add JSON settings persistence`

### Step 6: SearchViewModel

- **Tests first** (with a faked `IGeocodingService`): blank text disables Search, and typing re-evaluates it; results populate and replace earlier ones; no matches → "No places found" message; a service failure shows its message, cleared by the next search; cancel stops the search and leaves no message; selecting a result raises `LocationSelected`, and clearing the selection doesn't.
- **Implement:** `SearchViewModel` (§4.4, §4.6): `SearchText`, `SearchCommand` (async, with the generated `SearchCancelCommand`), `Results`, `SelectedResult`, `StatusMessage` and the `LocationSelected` event. Core gets its CommunityToolkit.Mvvm reference and the tests their NSubstitute reference in this step.

**Check:** red and green runs reported; all tests pass.
**Commit:** `Add SearchViewModel`

### Step 7: MainViewModel and display ViewModels

Done in two red → green cycles: the display ViewModels first, then `MainViewModel`.

- **Tests first**, in this order, since each builds on the last (faked services, and a fixed `TimeProvider` in a set time zone):
  1. display ViewModels: a metric report shown in Metric and in Imperial units; rounding half away from zero; no "-0"; "Today" and short day names; a missing chance of rain shows nothing
  2. Load → Loading → Loaded, with the last-updated time in local time; the location name leaves out missing parts; previous data stays visible while loading; failure → Error with a message; Retry and Refresh reload, each enabled only when it applies
  3. Cancel reverts to the previous data and location, or to Empty if there was none; a new selection cancels the previous load without showing a cancel note or the empty panel, even briefly
  4. a unit toggle updates the display and saves settings **without calling the service**, also with nothing loaded; a toggle during a load doesn't cancel it
  5. startup restores the units and the saved location and loads it; only a successful load saves the location; picking a search result loads it
- **Implement:**
  - `CurrentConditionsViewModel` and `DayForecastViewModel`, built from the metric report in the selected units, with shared formatting in `DisplayFormat`
  - `MainViewModel` (§4.4–§4.6): the `ViewState` machine, `ErrorMessage` and `StatusMessage`; `SelectLocation`, `Refresh`, `Retry`, `Cancel` and `ToggleUnits`; a `CancellationTokenSource` per load; the last report kept for unit toggles; `InitializeAsync()`; settings saves; last-updated time from `TimeProvider` (P5)

**Check:** red and green runs reported; all tests pass. This completes all of Core.
**Commit:** `Add MainViewModel with load, cancel and unit toggle`

### Step 8: WPF host and dependency injection

- `App.xaml`: no `StartupUri`, `ThemeMode="System"` (Fluent, D8).
- `App.xaml.cs` (§4.8): builds the Generic Host, calls `AddOpenMeteoClients()`, registers settings, `TimeProvider.System`, ViewModels and `MainWindow`, shows the window with its DataContext, calls `InitializeAsync()`, and disposes the host on exit.
- `MainWindow`: a basic layout bound to `MainViewModel` (state text, search box, unit toggle), enough to prove the app works from end to end. The finished views come in step 9.

**Check:** the app starts, follows the Windows light/dark setting, finds a city, loads its weather, and reopens it on the next launch.
**Commit:** `Wire up WPF host with dependency injection`

### Step 9: Views, styling and converters

- `SearchView` and `WeatherView` as `UserControl`s, plus the layout in §7.1, the footer credit and the last-updated time.
- Right-panel states with a `ContentControl` and `DataTrigger`s (§7.2): Empty message; Loading overlay with a progress bar and **Cancel**, previous data dimmed; Error with **Retry**.
- `DataTemplate`s for forecast cards and search results. The results show the place name over its region and country, from `Location.RegionAndCountry`, which is test-driven in Core along with `Location.FullName`.
- Converters: condition + `IsDay` → Unicode weather symbol in Segoe UI Symbol (§7.3); null → `Visibility`, with WPF's own `BooleanToVisibilityConverter` for bools. These are thin lookups with no other logic (§2).
- `Resources/` dictionaries for sizes and styles, with no hard-coded colors (§7.3).
- Enter-to-search `KeyBinding`, `d:DataContext` design-time data, `AutomationProperties.Name` on icon-only buttons, full keyboard navigation (§7.4).
- Code-behind holds only `InitializeComponent()`.
- Found while checking this step, fixed test-first in Core: overlapping settings saves could leave the older units saved, and exit didn't wait for a save still running. Saves now run in order, and `App.OnExit` waits for them (§6).

**Check:** you can try every state by hand: empty, loading, cancel, error (for example with the network off) and retry, loaded, unit toggle, light and dark themes, keyboard only.
**Commit:** `Add views, styles and converters`

### Step 9a: Pick search results on click or Enter, without reloading the shown location

Added during the step 9 review. Picking a result whenever the list selection changed using arrow keys (step 6) had two problems: the arrow keys loaded every place they passed, and a result whose load was canceled couldn't be picked again, since its selection didn't change.

- **Tests first** (`SearchViewModel`): selecting a result only highlights it; `PickResultCommand` raises `LocationSelected` and selects the result; picking the same result again raises it again; picking with nothing selected does nothing. The `MainViewModel` test for picking a search result goes through the command. Also from the review (`MainViewModel`): selecting the location already shown makes no request, also while another place loads (that load is canceled quietly) or after another place failed; a running refresh of it is left to finish; Refresh still reloads it.
- **Implement:** `PickResultCommand` on `SearchViewModel`, and remove the pick on selection change. The short circuit goes in `MainViewModel.SelectLocation`, the only place that knows which report is shown; `LoadAsync`, which Refresh and Retry use, is unchanged. In `SearchView`, a click on a result or Enter in the list runs the command; each result's template fills its item so a click anywhere on it counts.

**Check:** red and green runs reported; all tests pass; in the app, the arrow keys move through the results without loading, Enter or a click loads one, and picking the shown location again doesn't reload it.
**Commit:** `Pick search results on click or Enter`

### Step 10: Continuous integration

- `.github/workflows/build.yml` (§8.2): on push and PR to `main`, `windows-latest`, set up .NET from `global.json`, restore, build Release, test.

**Check:** the YAML is valid. The first real run happens after the push in step 12.
**Commit:** `Add GitHub Actions build workflow`

### Step 11: README

- Root `README.md` (§8.3): screenshot, features, requirements, how to run, architecture summary linking to `docs/design.md`, build badge, Open-Meteo credit (CC BY 4.0), license.
- Screenshot at `docs/images/screenshot.png`. Claude can take it by running the app, or Software Engineer can supply one.

**Check:** the README reads correctly in VS Code's Markdown preview.
**Commit:** `Add README with screenshot`

### Step 12: Publish to GitHub (no commit)

The GitHub CLI isn't installed, so this step is yours:

1. Create an empty public repository `simple-wpf-mvvm-weather-ai-assisted` on GitHub (no README, license or .gitignore).
2. Give Claude the URL. Claude adds it as `origin` and pushes `main`, after you confirm the push.
3. Check that the Actions run passes and the badge shows green. If CI fails, fixing it is one more reviewed commit.

## 5. After v1

The stretch features (design §2) are not planned. Each would get its own short design addition and plan before any work starts.

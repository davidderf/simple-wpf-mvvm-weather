# simple-wpf-mvvm-weather-ai-assisted

[![Build](https://github.com/davidderf/simple-wpf-mvvm-weather-ai-assisted/actions/workflows/build.yml/badge.svg)](https://github.com/davidderf/simple-wpf-mvvm-weather-ai-assisted/actions/workflows/build.yml)

A small WPF desktop app that shows current conditions and a 7-day forecast for any city. It's a sample of clean WPF and MVVM on .NET 10, small enough to read in about 15 minutes.

![The app showing Seattle's current weather and 7-day forecast, with city search results on the left](docs/images/screenshot.png)

## Features

- **City search**: type a city, press Enter, and pick from the matches. The arrow keys move through the results; a click or Enter loads one.
- **Current conditions**: temperature, feels-like, description, humidity and wind.
- **7-day forecast**: day, high and low, and chance of rain.
- **°F / °C switch**: converts what's on screen without a new request.
- **Loading, error and empty states**, with **Cancel** while loading and **Retry** after an error.
- **Automatic retries** for brief network and server failures, before any error is shown.
- **Remembers** the last location and units, and reloads them at startup.
- Follows the Windows **light or dark** setting (WPF Fluent theme).

## Run it

You need Windows (built and tested on Windows 11) and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). No API key or sign-up is needed.

```
git clone https://github.com/davidderf/simple-wpf-mvvm-weather-ai-assisted.git
cd simple-wpf-mvvm-weather-ai-assisted
dotnet run --project src/WeatherApp
```

Run the tests with `dotnet test`.

Settings are saved to `%LocalAppData%\WeatherApp\settings.json`. Delete that file to start fresh.

## How it's built

| Project | What it holds |
| --- | --- |
| `src/WeatherApp.Core` | Models, the Open-Meteo clients, settings and **all the ViewModels**. Plain `net10.0` with no WPF reference, so the ViewModels can't depend on WPF and test without it. |
| `src/WeatherApp` | The WPF app: startup and dependency injection, views, styles and two small converters. Code-behind holds only `InitializeComponent()`. |
| `tests/WeatherApp.Core.Tests` | Unit tests for everything in Core, with faked services and recorded API responses. No network needed. |

Some of the techniques it shows:

- **MVVM with CommunityToolkit.Mvvm**: generated properties and commands, including async commands with cancellation.
- **A view state machine** (Empty, Loading, Loaded, Error) shown with `DataTrigger`s and `DataTemplate`s.
- **Generic Host** for dependency injection, with typed `HttpClient`s and Microsoft's standard resilience handler for retries and timeouts.
- **Cancellation**: the user can cancel a load, and a new selection quietly replaces one still running.
- **Testable time and storage**: an injected `TimeProvider`, and a settings file written safely through a temp file.

The full design, including the decisions and their reasons, is in [docs/design.md](docs/design.md).

## How it was made

This is an AI-assisted project. A software engineer and Claude, an AI assistant, agreed on the [design](docs/design.md), then an [implementation plan](docs/implementation-plan.md). Claude then built it one reviewed step at a time, with one commit per step. All Core code was written test-first. Each step's report showed the failing tests before the code, and the passing tests after. The engineer reviewed and approved every commit.

## Credits and license

Weather data by [Open-Meteo.com](https://open-meteo.com/), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

The code is under the [MIT License](LICENSE).

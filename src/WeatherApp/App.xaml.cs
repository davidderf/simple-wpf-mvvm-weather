using System.Windows;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using WeatherApp.Core.OpenMeteo;
using WeatherApp.Core.Services;
using WeatherApp.Core.Settings;
using WeatherApp.Core.ViewModels;

namespace WeatherApp;

/// <summary>Builds the Generic Host, shows the main window and restores the last session (design §4.8).</summary>
public partial class App : Application
{
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(5);

    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var builder = Host.CreateApplicationBuilder(e.Args);
        builder.Services.AddOpenMeteoClients();
        builder.Services.AddSingleton<ISettingsService>(new JsonSettingsService(JsonSettingsService.DefaultFilePath));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<SearchViewModel>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        _host = builder.Build();
        await _host.StartAsync();

        var mainViewModel = _host.Services.GetRequiredService<MainViewModel>();
        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.DataContext = mainViewModel;
        mainWindow.Show();

        await mainViewModel.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            // Let a settings save still running (for example, right after a unit switch) finish.
            // Nothing awaited here resumes on the UI thread, so waiting can't deadlock.
            _host.Services.GetRequiredService<ISettingsService>().WaitForPendingSavesAsync().Wait(ShutdownTimeout);
            _host.StopAsync(ShutdownTimeout).GetAwaiter().GetResult();
            _host.Dispose();
        }

        base.OnExit(e);
    }
}

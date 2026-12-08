using System.IO;
using System.Windows;
using System.Windows.Threading;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace DesktopControlCenter.App;

/// <summary>
/// Application entry point. Builds the dependency-injection container, loads
/// settings, shows the floating panel and shuts the host down cleanly.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    /// <summary>Service provider used by windows and view models.</summary>
    public static IServiceProvider Services =>
        ((App)Current)._services ?? throw new InvalidOperationException("Application services are not initialised.");

    /// <inheritdoc />
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppPaths paths = new();
        paths.EnsureCreated();

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(paths.LogsFolder, "app-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                shared: false)
            .CreateLogger();

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        ServiceCollection collection = new();
        collection.AddLogging(builder => builder.AddSerilog(Log.Logger, dispose: true));
        collection.AddSingleton(paths);
        collection.AddSingleton<ISettingsService, JsonSettingsService>();

        _services = collection.BuildServiceProvider();

        ISettingsService settings = _services.GetRequiredService<ISettingsService>();
        await settings.LoadAsync().ConfigureAwait(true);

        MainWindow window = new();
        MainWindow = window;
        window.Show();

        Log.Information("{Product} {Version} started.", Branding.ProductName, Branding.Version);
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled UI exception.");
        e.Handled = false;
    }
}

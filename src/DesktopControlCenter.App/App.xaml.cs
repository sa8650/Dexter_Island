using System.IO;
using System.Windows;
using System.Windows.Threading;
using DesktopControlCenter.App.ViewModels;
using DesktopControlCenter.App.ViewModels.Destinations;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Infrastructure;
using DesktopControlCenter.Infrastructure.Windows;
using DesktopControlCenter.Launcher;
using DesktopControlCenter.Productivity;
using DesktopControlCenter.SystemMonitor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace DesktopControlCenter.App;

/// <summary>
/// Application entry point: builds the service container, initialises storage,
/// enforces a single instance, and shows the floating panel.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    /// <summary>Service provider used by windows and view models.</summary>
    public static IServiceProvider Services =>
        ((App)Current)._services
        ?? throw new InvalidOperationException("Application services are not initialised.");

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
                shared: false,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        ServiceCollection collection = new();
        collection.AddLogging(builder => builder.AddSerilog(Log.Logger, dispose: true));
        collection.AddSingleton(paths);

        collection.AddDesktopControlCenterInfrastructure();
        collection.AddSystemMonitor();
        collection.AddProductivity();
        collection.AddLauncher();

        collection.AddSingleton<INotificationService>(sp => new TrayNotificationService(
            () => MainWindow as ITrayIconHandle,
            sp.GetRequiredService<ILogger<TrayNotificationService>>()));

        collection.AddSingleton<OverviewViewModel>();
        collection.AddSingleton<SystemViewModel>();
        collection.AddSingleton<LauncherViewModel>();
        collection.AddSingleton<NotesViewModel>();
        collection.AddSingleton<TasksViewModel>();
        collection.AddSingleton<ClipboardViewModel>();
        collection.AddSingleton<ToolsViewModel>();
        collection.AddSingleton<SettingsViewModel>();
        collection.AddSingleton<ShellViewModel>();

        _services = collection.BuildServiceProvider();

        try
        {
            await InitializeAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Log.Fatal(ex, "Startup failed.");
            MessageBox.Show(
                "Desktop Control Center could not start because its local data folder is not usable.\n\n" + ex.Message,
                Branding.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async Task InitializeAsync()
    {
        ILogger logger = Services.GetRequiredService<ILogger<App>>();

        ISingleInstanceGuard guard = Services.GetRequiredService<ISingleInstanceGuard>();
        if (!guard.IsFirstInstance)
        {
            guard.SignalExistingInstance();
            logger.LogInformation("Another instance is already running; exiting.");
            Shutdown();
            return;
        }

        ISettingsService settings = Services.GetRequiredService<ISettingsService>();
        await settings.LoadAsync().ConfigureAwait(true);

        IDatabase database = Services.GetRequiredService<IDatabase>();
        int schema = await database.InitializeAsync().ConfigureAwait(true);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Local database ready at schema version {Schema}.", schema);
        }

        IStartupService startup = Services.GetRequiredService<IStartupService>();
        if (settings.Current.Panel.LaunchAtStartup && !startup.IsEnabled)
        {
            startup.SetEnabled(true);
        }

        SystemMonitor.Services.MonitoringService monitoring =
            Services.GetRequiredService<SystemMonitor.Services.MonitoringService>();
        await monitoring.StartAsync(CancellationToken.None).ConfigureAwait(true);

        Productivity.Clipboard.ClipboardHistoryService clipboard =
            Services.GetRequiredService<Productivity.Clipboard.ClipboardHistoryService>();
        clipboard.ApplySettings();

        Productivity.Timer.PomodoroService pomodoro =
            Services.GetRequiredService<Productivity.Timer.PomodoroService>();
        await pomodoro.InitializeAsync().ConfigureAwait(true);

        MainWindow window = new();
        MainWindow = window;
        window.Show();

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("{Product} {Version} started.", Branding.ProductName, Branding.Version);
        }
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_services is not null)
            {
                _services.GetService<SystemMonitor.Services.MonitoringService>()?.StopAsync(CancellationToken.None)
                    .GetAwaiter().GetResult();

                _services.GetService<Productivity.Clipboard.ClipboardHistoryService>()?.Dispose();
                _services.GetService<Productivity.Timer.PomodoroService>()?.Dispose();
                _services.GetService<IHotkeyService>()?.Dispose();
                _services.GetService<ISingleInstanceGuard>()?.Dispose();
                _services.GetService<IThemeWatcher>()?.Dispose();
                _services.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Shutdown encountered a problem.");
        }
        finally
        {
            Log.Information("Shutdown complete.");
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled user-interface exception.");

        // A background failure in one feature must not terminate the whole app;
        // the error is logged and surfaced through the footer instead.
        e.Handled = true;
        if (MainWindow?.DataContext is ShellViewModel shell)
        {
            shell.ReportStatus("Something went wrong. Details were written to the log.");
        }
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled application exception.");
}

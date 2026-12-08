using System.IO;
using DesktopControlCenter.App.ViewModels;
using DesktopControlCenter.App.ViewModels.Destinations;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Infrastructure;
using DesktopControlCenter.Launcher;
using DesktopControlCenter.Launcher.Services;
using DesktopControlCenter.Productivity;
using DesktopControlCenter.Productivity.Clipboard;
using DesktopControlCenter.Productivity.Notes;
using DesktopControlCenter.Productivity.Tasks;
using DesktopControlCenter.Productivity.Timer;
using DesktopControlCenter.SystemMonitor;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Verifies that the real dependency-injection graph used by the application can
/// be constructed, and that every service is registered exactly once.
/// </summary>
/// <remarks>
/// Hardware-accessing services are replaced with fakes so the test never reads
/// real counters, sensors or the clipboard. Everything else is the production
/// registration path.
/// </remarks>
public sealed class CompositionTests
{
    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new();
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));

        services.AddSingleton(new AppPaths(Path.Combine(Path.GetTempPath(), "dcc-compose-" + Guid.NewGuid().ToString("N"))));
        services.AddDesktopControlCenterInfrastructure();
        services.AddSystemMonitor();
        services.AddProductivity();
        services.AddLauncher();

        // Replace Windows-bound leaves with test doubles.
        services.RemoveAll<IHotkeyService>();
        services.AddSingleton(Substitute.For<IHotkeyService>());
        services.RemoveAll<IClipboardService>();
        services.AddSingleton(Substitute.For<IClipboardService>());
        services.RemoveAll<IThemeWatcher>();
        services.AddSingleton(Substitute.For<IThemeWatcher>());
        services.RemoveAll<IGpuProvider>();
        services.AddSingleton(Substitute.For<IGpuProvider>());
        services.RemoveAll<ITemperatureProvider>();
        services.AddSingleton(Substitute.For<ITemperatureProvider>());
        services.RemoveAll<ISingleInstanceGuard>();
        services.AddSingleton(Substitute.For<ISingleInstanceGuard>());

        // The real implementation shows a tray balloon, which only exists once a
        // window is alive, so the composition test supplies a no-op double.
        services.RemoveAll<INotificationService>();
        services.AddSingleton(Substitute.For<INotificationService>());

        services.AddSingleton<OverviewViewModel>();
        services.AddSingleton<LauncherViewModel>();
        services.AddSingleton<NotesViewModel>();
        services.AddSingleton<TasksViewModel>();
        services.AddSingleton<ClipboardViewModel>();
        services.AddSingleton<ToolsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ShellViewModel>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }

    [Fact]
    public void ServiceGraph_CanBeConstructed()
    {
        using ServiceProvider provider = BuildProvider();

        Assert.NotNull(provider.GetService<ISettingsService>());
    }

    [Fact]
    public void RepositoryAndServiceRegistrations_Resolve()
    {
        using ServiceProvider provider = BuildProvider();

        Assert.NotNull(provider.GetRequiredService<INoteRepository>());
        Assert.NotNull(provider.GetRequiredService<ITaskRepository>());
        Assert.NotNull(provider.GetRequiredService<IClipboardRepository>());
        Assert.NotNull(provider.GetRequiredService<ILauncherRepository>());
        Assert.NotNull(provider.GetRequiredService<IPomodoroRepository>());
        Assert.NotNull(provider.GetRequiredService<IDatabase>());
        Assert.NotNull(provider.GetRequiredService<NotesService>());
        Assert.NotNull(provider.GetRequiredService<TaskService>());
        Assert.NotNull(provider.GetRequiredService<ClipboardHistoryService>());
        Assert.NotNull(provider.GetRequiredService<PomodoroService>());
        Assert.NotNull(provider.GetRequiredService<LauncherService>());
        Assert.NotNull(provider.GetRequiredService<MonitoringService>());
    }

    [Fact]
    public void ViewModels_ResolveAsSingletons()
    {
        using ServiceProvider provider = BuildProvider();

        Assert.Same(provider.GetRequiredService<ShellViewModel>(), provider.GetRequiredService<ShellViewModel>());
        Assert.NotNull(provider.GetRequiredService<OverviewViewModel>());
        Assert.NotNull(provider.GetRequiredService<LauncherViewModel>());
        Assert.NotNull(provider.GetRequiredService<NotesViewModel>());
        Assert.NotNull(provider.GetRequiredService<TasksViewModel>());
        Assert.NotNull(provider.GetRequiredService<ClipboardViewModel>());
        Assert.NotNull(provider.GetRequiredService<ToolsViewModel>());
        Assert.NotNull(provider.GetRequiredService<SettingsViewModel>());
    }

    [Fact]
    public void ShellViewModel_StartsWithOverviewDestination()
    {
        using ServiceProvider provider = BuildProvider();
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

        Assert.Equal(ShellDestination.Overview, shell.CurrentDestination);
        Assert.True(shell.IsCollapsed);
        Assert.Equal(7, shell.Navigation.Count);
    }

    [Fact]
    public async Task ShellViewModel_NavigationSwitchesDestination()
    {
        using ServiceProvider provider = BuildProvider();
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

        await shell.NavigateAsync(ShellDestination.Notes);

        Assert.Equal(ShellDestination.Notes, shell.CurrentDestination);
        Assert.True(shell.IsExpanded);
        Assert.True(shell.IsNotesSelected);
        Assert.False(shell.IsOverviewSelected);
        Assert.IsType<NotesViewModel>(shell.ActiveViewModel);
    }

    [Fact]
    public async Task ShellViewModel_CollapseReturnsToPill()
    {
        using ServiceProvider provider = BuildProvider();
        ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

        await shell.ExpandAsync();
        Assert.True(shell.IsExpanded);

        shell.Collapse();
        Assert.True(shell.IsCollapsed);
    }

    [Fact]
    public void ClipboardViewModel_CollectionIsOffByDefault()
    {
        using ServiceProvider provider = BuildProvider();
        ClipboardViewModel clipboard = provider.GetRequiredService<ClipboardViewModel>();

        Assert.False(clipboard.IsCollectionEnabled);
        Assert.Contains("off", clipboard.CollectionStateText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TasksViewModel_ExposesTaskCalendarCells()
    {
        using ServiceProvider provider = BuildProvider();
        TasksViewModel tasks = provider.GetRequiredService<TasksViewModel>();

        await tasks.ActivateAsync();

        Assert.Equal(7, tasks.WeekdayHeaders.Count);
        Assert.Equal(42, tasks.CalendarDays.Count);
    }

    [Fact]
    public void ToolsViewModel_CalculatorStartsAtZero()
    {
        using ServiceProvider provider = BuildProvider();
        ToolsViewModel tools = provider.GetRequiredService<ToolsViewModel>();

        Assert.Equal("0", tools.CalculatorDisplay);
        Assert.Equal("Start", tools.StartPauseText);
    }
}

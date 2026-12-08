using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Infrastructure.Database;
using DesktopControlCenter.Infrastructure.Settings;
using DesktopControlCenter.Infrastructure.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace DesktopControlCenter.Infrastructure;

/// <summary>Registers infrastructure services with the dependency-injection container.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds settings, database, repositories and Windows platform services.</summary>
    /// <param name="services">Container to extend.</param>
    public static IServiceCollection AddDesktopControlCenterInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<SqliteDatabase>();
        services.AddSingleton<IDatabase>(sp => sp.GetRequiredService<SqliteDatabase>());

        services.AddSingleton<INoteRepository, NoteRepository>();
        services.AddSingleton<ITaskRepository, TaskRepository>();
        services.AddSingleton<IClipboardRepository, ClipboardRepository>();
        services.AddSingleton<ILauncherRepository, LauncherRepository>();
        services.AddSingleton<IPomodoroRepository, PomodoroRepository>();

        services.AddSingleton<IWindowPlacementService, WindowPlacementService>();
        services.AddSingleton<ISingleInstanceGuard, SingleInstanceGuard>();
        services.AddSingleton<IStartupService, StartupService>();
        services.AddSingleton<IHotkeyService, GlobalHotkeyService>();
        services.AddSingleton<IClipboardService, WindowsClipboardService>();
        services.AddSingleton<IProcessLauncher, WindowsProcessLauncher>();
        services.AddSingleton<IThemeWatcher, WindowsThemeWatcher>();

        return services;
    }
}

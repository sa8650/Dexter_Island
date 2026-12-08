using DesktopControlCenter.Launcher.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DesktopControlCenter.Launcher;

/// <summary>Registers the desktop launcher.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the shortcut index and launcher service.</summary>
    /// <param name="services">Container to extend.</param>
    public static IServiceCollection AddLauncher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ShortcutIndex>();
        services.AddSingleton<LauncherService>();

        return services;
    }
}

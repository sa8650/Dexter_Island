using DesktopControlCenter.Productivity.Clipboard;
using DesktopControlCenter.Productivity.Notes;
using DesktopControlCenter.Productivity.Tasks;
using DesktopControlCenter.Productivity.Timer;
using Microsoft.Extensions.DependencyInjection;

namespace DesktopControlCenter.Productivity;

/// <summary>Registers the productivity services.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds notes, tasks, clipboard history and the Pomodoro timer.</summary>
    /// <param name="services">Container to extend.</param>
    public static IServiceCollection AddProductivity(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<NotesService>();
        services.AddSingleton<TaskService>();
        services.AddSingleton<ClipboardHistoryService>();
        services.AddSingleton<PomodoroService>();

        return services;
    }
}

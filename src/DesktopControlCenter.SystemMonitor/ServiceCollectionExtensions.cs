using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DesktopControlCenter.SystemMonitor;

/// <summary>Registers hardware providers and the monitoring service.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds the system monitor to the container.</summary>
    /// <param name="services">Container to extend.</param>
    public static IServiceCollection AddSystemMonitor(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ICpuUsageProvider, WindowsCpuUsageProvider>();
        services.AddSingleton<IMemoryProvider, WindowsMemoryProvider>();
        services.AddSingleton<IDiskProvider, WindowsDiskProvider>();
        services.AddSingleton<INetworkProvider, WindowsNetworkProvider>();
        services.AddSingleton<IBatteryProvider, WindowsBatteryProvider>();
        services.AddSingleton<IGpuProvider, WindowsGpuProvider>();
        services.AddSingleton<ITemperatureProvider, WindowsTemperatureProvider>();

        services.AddSingleton<MetricsAggregator>();
        services.AddSingleton<MonitoringService>();

        return services;
    }
}

using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Combines the individual hardware providers into a single
/// <see cref="SystemMetrics"/> snapshot.
/// </summary>
/// <remarks>
/// A failure in one optional provider must never prevent the others from
/// reporting. Each provider is therefore isolated: an exception turns that one
/// metric into "unavailable" and is logged at debug level.
/// </remarks>
public sealed class MetricsAggregator
{
    private readonly ICpuUsageProvider _cpu;
    private readonly IMemoryProvider _memory;
    private readonly IDiskProvider _disks;
    private readonly INetworkProvider _network;
    private readonly IBatteryProvider _battery;
    private readonly IGpuProvider _gpu;
    private readonly ITemperatureProvider _temperature;
    private readonly ILogger<MetricsAggregator> _logger;

    /// <summary>Creates the aggregator.</summary>
    /// <param name="cpu">CPU usage provider.</param>
    /// <param name="memory">Memory provider.</param>
    /// <param name="disks">Disk provider.</param>
    /// <param name="network">Network provider.</param>
    /// <param name="battery">Battery provider.</param>
    /// <param name="gpu">GPU provider.</param>
    /// <param name="temperature">Temperature provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public MetricsAggregator(
        ICpuUsageProvider cpu,
        IMemoryProvider memory,
        IDiskProvider disks,
        INetworkProvider network,
        IBatteryProvider battery,
        IGpuProvider gpu,
        ITemperatureProvider temperature,
        ILogger<MetricsAggregator> logger)
    {
        _cpu = cpu ?? throw new ArgumentNullException(nameof(cpu));
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _disks = disks ?? throw new ArgumentNullException(nameof(disks));
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _battery = battery ?? throw new ArgumentNullException(nameof(battery));
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _temperature = temperature ?? throw new ArgumentNullException(nameof(temperature));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Takes one snapshot of every metric.</summary>
    /// <param name="options">Which optional metrics to include.</param>
    /// <param name="cancellationToken">Cancels the sampling.</param>
    public SystemMetrics Capture(in SamplingOptions options, CancellationToken cancellationToken = default)
    {
        DateTimeOffset capturedAt = DateTimeOffset.UtcNow;

        double? cpu = Try(() => _cpu.IsSupported ? _cpu.ReadPercent(cancellationToken) : null, "CPU");
        (long Total, long Used, long Available)? memory = TryMemory();

        IReadOnlyList<DiskMetrics> disks = options.IncludeDisks
            ? Try(() => _disks.IsSupported ? _disks.Read(cancellationToken) : [], "disk") ?? []
            : [];

        NetworkMetrics network = _network.IsSupported
            ? Try(() => _network.Read(capturedAt), "network") ?? NetworkMetrics.None
            : NetworkMetrics.None;

        BatteryMetrics? battery = _battery.IsSupported ? Try(() => _battery.Read(), "battery") : null;

        double? gpu = options.IncludeGpu && _gpu.IsSupported
            ? Try(() => _gpu.ReadPercent(), "GPU")
            : null;

        double? cpuTemperature = options.IncludeTemperatures && _temperature.IsSupported
            ? Try(() => _temperature.ReadCpuCelsius(), "CPU temperature")
            : null;

        double? gpuTemperature = options.IncludeTemperatures && _temperature.IsSupported
            ? Try(() => _temperature.ReadGpuCelsius(), "GPU temperature")
            : null;

        return new SystemMetrics(
            cpu,
            memory?.Total,
            memory?.Used,
            memory?.Available,
            disks,
            network,
            battery,
            gpu,
            cpuTemperature,
            gpuTemperature,
            capturedAt);
    }

    private (long Total, long Used, long Available)? TryMemory()
    {
        if (!_memory.IsSupported)
        {
            return null;
        }

        try
        {
            return _memory.Read();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            _logger.LogDebug(ex, "The {Metric} provider failed; reporting unavailable.", "memory");
            return null;
        }
    }

    private T? Try<T>(Func<T?> read, string metric)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            _logger.LogDebug(ex, "The {Metric} provider failed; reporting unavailable.", metric);
            return default;
        }
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is not OperationCanceledException;

    /// <summary>Options controlling which optional metrics are sampled.</summary>
    /// <param name="IncludeDisks">Sample volume capacity.</param>
    /// <param name="IncludeGpu">Sample GPU utilisation.</param>
    /// <param name="IncludeTemperatures">Sample temperature sensors.</param>
    public readonly record struct SamplingOptions(bool IncludeDisks, bool IncludeGpu, bool IncludeTemperatures)
    {
        /// <summary>Defaults used by the settings model and tests.</summary>
        public static SamplingOptions Default => new(true, false, true);
    }
}

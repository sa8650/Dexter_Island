using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Interfaces;

/// <summary>
/// Reads instantaneous CPU utilisation.
/// </summary>
/// <remarks>
/// Implementations may hold state between calls (the Windows counter needs two
/// readings), and must return null instead of guessing when the platform cannot
/// provide a value.
/// </remarks>
public interface ICpuUsageProvider
{
    /// <summary>Reads CPU utilisation as a 0..100 percentage.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    double? ReadPercent(CancellationToken cancellationToken = default);

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>Reads physical memory usage.</summary>
public interface IMemoryProvider
{
    /// <summary>Reads total and in-use physical memory in bytes.</summary>
    (long TotalBytes, long UsedBytes, long AvailableBytes)? Read();

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>Enumerates ready fixed and removable volumes.</summary>
public interface IDiskProvider
{
    /// <summary>Reads every mounted volume.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    IReadOnlyList<DiskMetrics> Read(CancellationToken cancellationToken = default);

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>Reads cumulative network byte counters and derives rates.</summary>
public interface INetworkProvider
{
    /// <summary>Reads the current counters and computes rates since the previous call.</summary>
    /// <param name="capturedAt">Timestamp of this sample.</param>
    NetworkMetrics Read(DateTimeOffset capturedAt);

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>Reads battery state.</summary>
public interface IBatteryProvider
{
    /// <summary>Reads battery state, or null when no battery exists.</summary>
    BatteryMetrics? Read();

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>Reads GPU utilisation where a supported performance counter exists.</summary>
public interface IGpuProvider
{
    /// <summary>Reads GPU utilisation 0..100, or null when no counter is available.</summary>
    double? ReadPercent();

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

/// <summary>
/// Reads temperature sensors where the platform exposes them reliably.
/// </summary>
/// <remarks>
/// Windows does not offer a general, dependable temperature API. This provider
/// therefore reports unavailable on machines without a supported sensor, which
/// is the honest answer, rather than inventing a plausible number.
/// </remarks>
public interface ITemperatureProvider
{
    /// <summary>Reads the CPU temperature in degrees Celsius, or null when unavailable.</summary>
    double? ReadCpuCelsius();

    /// <summary>Reads the GPU temperature in degrees Celsius, or null when unavailable.</summary>
    double? ReadGpuCelsius();

    /// <summary>True when this provider can produce readings on the current machine.</summary>
    bool IsSupported { get; }
}

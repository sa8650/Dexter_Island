namespace DesktopControlCenter.Core.Models;

/// <summary>
/// One immutable set of hardware readings. A reading is either a real measured
/// number or explicitly unavailable; it is never fabricated.
/// </summary>
/// <param name="CpuUsagePercent">CPU utilisation 0..100, or null when unavailable.</param>
/// <param name="MemoryTotalBytes">Installed physical memory, or null.</param>
/// <param name="MemoryUsedBytes">Committed physical memory in use, or null.</param>
/// <param name="MemoryAvailableBytes">Physical memory available for allocation, or null.</param>
/// <param name="Disks">Per-volume storage readings.</param>
/// <param name="Network">Network throughput reading.</param>
/// <param name="Battery">Battery reading, or null on a machine without a battery.</param>
/// <param name="GpuUsagePercent">GPU utilisation 0..100 when a counter exists.</param>
/// <param name="CpuTemperatureCelsius">CPU temperature when a reliable sensor exists.</param>
/// <param name="GpuTemperatureCelsius">GPU temperature when a reliable sensor exists.</param>
/// <param name="CapturedAt">When the sample was taken.</param>
public sealed record SystemMetrics(
    double? CpuUsagePercent,
    long? MemoryTotalBytes,
    long? MemoryUsedBytes,
    long? MemoryAvailableBytes,
    IReadOnlyList<DiskMetrics> Disks,
    NetworkMetrics Network,
    BatteryMetrics? Battery,
    double? GpuUsagePercent,
    double? CpuTemperatureCelsius,
    double? GpuTemperatureCelsius,
    DateTimeOffset CapturedAt)
{
    /// <summary>Memory utilisation 0..1, or null when the total is unknown.</summary>
    public double? MemoryUsageRatio =>
        MemoryTotalBytes is > 0 && MemoryUsedBytes is { } used
            ? Math.Clamp((double)used / MemoryTotalBytes.Value, 0, 1)
            : null;

    /// <summary>Memory available in bytes, derived when the platform did not report it directly.</summary>
    public long? MemoryAvailableResolved =>
        MemoryAvailableBytes ??
        (MemoryTotalBytes is { } total && MemoryUsedBytes is { } used ? Math.Max(0, total - used) : null);

    /// <summary>Total capacity of every fixed drive, or null when no drive was readable.</summary>
    public long? StorageTotalBytes => Disks.Count == 0 ? null : Disks.Sum(d => d.TotalBytes);

    /// <summary>Free space across every fixed drive, or null when no drive was readable.</summary>
    public long? StorageFreeBytes => Disks.Count == 0 ? null : Disks.Sum(d => d.FreeBytes);

    /// <summary>Storage utilisation 0..1, or null when no drive was readable.</summary>
    public double? StorageUsageRatio =>
        StorageTotalBytes is > 0 && StorageFreeBytes is { } free
            ? Math.Clamp((double)(StorageTotalBytes.Value - free) / StorageTotalBytes.Value, 0, 1)
            : null;

    /// <summary>An empty reading used before the first sample completes.</summary>
    public static SystemMetrics Empty { get; } = new(
        null, null, null, null,
        [], NetworkMetrics.None, null, null, null, null,
        DateTimeOffset.UtcNow);
}

/// <summary>Storage reading for a single volume.</summary>
/// <param name="Name">Drive root such as <c>C:\</c>.</param>
/// <param name="Label">Volume label, or an empty string.</param>
/// <param name="TotalBytes">Volume capacity in bytes.</param>
/// <param name="FreeBytes">Free space in bytes.</param>
/// <param name="IsReady">False when the volume is not mounted or not readable.</param>
public sealed record DiskMetrics(string Name, string Label, long TotalBytes, long FreeBytes, bool IsReady)
{
    /// <summary>Space used in bytes.</summary>
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);

    /// <summary>Utilisation 0..1, or null when the capacity is unknown.</summary>
    public double? UsageRatio =>
        IsReady && TotalBytes > 0 ? Math.Clamp((double)UsedBytes / TotalBytes, 0, 1) : null;
}

/// <summary>Network throughput measured between two samples.</summary>
/// <param name="DownloadBytesPerSecond">Receive rate, or null when no sample yet.</param>
/// <param name="UploadBytesPerSecond">Send rate, or null when no sample yet.</param>
/// <param name="TotalReceivedBytes">Total bytes received since boot.</param>
/// <param name="TotalSentBytes">Total bytes sent since boot.</param>
/// <param name="IsConnected">True when at least one interface is up.</param>
public sealed record NetworkMetrics(
    double? DownloadBytesPerSecond,
    double? UploadBytesPerSecond,
    long TotalReceivedBytes,
    long TotalSentBytes,
    bool IsConnected)
{
    /// <summary>An empty network reading.</summary>
    public static NetworkMetrics None { get; } = new(null, null, 0, 0, false);
}

/// <summary>Battery reading.</summary>
/// <param name="Percent">Charge 0..100.</param>
/// <param name="IsCharging">True when AC power is connected.</param>
/// <param name="RemainingTime">Estimated time to empty or full, when Windows provides it.</param>
/// <param name="IsAvailable">False when the machine has no battery.</param>
public sealed record BatteryMetrics(double? Percent, bool IsCharging, TimeSpan? RemainingTime, bool IsAvailable)
{
    /// <summary>A reading representing "no battery present".</summary>
    public static BatteryMetrics Unavailable { get; } = new(null, false, null, false);
}

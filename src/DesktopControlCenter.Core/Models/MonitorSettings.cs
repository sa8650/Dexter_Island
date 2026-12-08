namespace DesktopControlCenter.Core.Models;

/// <summary>Refresh cadence and history depth for the system monitor.</summary>
public sealed class MonitorSettings
{
    /// <summary>
    /// Sampling interval in milliseconds. Clamped to a safe range by
    /// <see cref="DesktopControlCenter.Core.Common.SettingsValidator"/>: polling hardware faster than
    /// once per second is never useful and wastes battery.
    /// </summary>
    public int SampleIntervalMs { get; set; } = 2000;

    /// <summary>Number of samples retained for the CPU graph.</summary>
    public int HistoryLength { get; set; } = 60;

    /// <summary>Ask the performance counter subsystem for disk counters.</summary>
    public bool IncludeDiskActivity { get; set; } = true;

    /// <summary>Ask for optional temperature sensors where the platform allows it.</summary>
    public bool IncludeTemperatures { get; set; } = true;

    /// <summary>Ask for GPU utilisation where a supported counter exists.</summary>
    public bool IncludeGpu { get; set; }

    /// <summary>Keep sampling while the panel is collapsed.</summary>
    public bool MonitorWhileCollapsed { get; set; } = true;
}

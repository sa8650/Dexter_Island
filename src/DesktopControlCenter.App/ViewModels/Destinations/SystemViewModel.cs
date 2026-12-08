using System.Collections.ObjectModel;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>
/// The System module: a focused dashboard for performance, network, battery and
/// the optional hardware sensors.
/// </summary>
/// <remarks>
/// This deliberately reuses <see cref="OverviewViewModel"/>'s live snapshot rather
/// than polling the hardware a second time. Sampling is expensive and two
/// independent pollers would double the cost and could disagree with each other.
/// The two screens therefore never derive a value independently: this class only
/// formats the same <see cref="SystemMetrics"/> record.
/// </remarks>
public sealed partial class SystemViewModel : ViewModels.ViewModelBase
{
    private readonly OverviewViewModel _source;

    /// <summary>Creates the System dashboard.</summary>
    /// <param name="source">Dashboard that owns the live metric snapshot.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public SystemViewModel(OverviewViewModel source, ILogger<SystemViewModel> logger)
        : base(logger)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _source.PropertyChanged += OnSourceChanged;
    }

    /// <summary>Raised when a new CPU history is available for the graph.</summary>
    public event EventHandler<IReadOnlyList<double>>? HistoryUpdated;

    /// <summary>Storage volumes, shared with the Home dashboard.</summary>
    public ObservableCollection<DiskRowViewModel> Disks => _source.Disks;

    /// <summary>Formatted CPU usage.</summary>
    public string CpuText => _source.CpuText;

    /// <summary>CPU ratio 0..1.</summary>
    public double CpuRatio => _source.CpuRatio;

    /// <summary>Average CPU usage across the retained history.</summary>
    public string CpuAverageText => _source.CpuAverageText;

    /// <summary>True when a CPU reading is available.</summary>
    public bool HasCpu => _source.HasCpu;

    /// <summary>Formatted memory usage percentage.</summary>
    public string MemoryText => _source.MemoryText;

    /// <summary>Memory ratio 0..1.</summary>
    public double MemoryRatio => _source.MemoryRatio;

    /// <summary>Formatted memory detail, for example <c>6.2 GB of 16.0 GB</c>.</summary>
    public string MemoryDetail => _source.MemoryDetail;

    /// <summary>Formatted available memory.</summary>
    public string MemoryAvailableText => _source.MemoryAvailableText;

    /// <summary>Formatted aggregate storage usage.</summary>
    public string StorageText => _source.StorageText;

    /// <summary>Storage ratio 0..1.</summary>
    public double StorageRatio => _source.StorageRatio;

    /// <summary>Formatted storage detail.</summary>
    public string StorageDetail => _source.StorageDetail;

    /// <summary>Formatted download rate.</summary>
    public string DownloadText => _source.DownloadText;

    /// <summary>Formatted upload rate.</summary>
    public string UploadText => _source.UploadText;

    /// <summary>Network availability description.</summary>
    public string NetworkStatus => _source.NetworkStatus;

    /// <summary>True when a network interface is up.</summary>
    public bool IsNetworkConnected =>
        _source.LatestMetrics?.Network.IsConnected ?? false;

    /// <summary>Formatted battery percentage.</summary>
    public string BatteryText => _source.BatteryText;

    /// <summary>Battery charging description.</summary>
    public string BatteryDetail => _source.BatteryDetail;

    /// <summary>Battery ratio 0..1.</summary>
    public double BatteryRatio => _source.BatteryRatio;

    /// <summary>True when the device reports a battery.</summary>
    public bool HasBattery => _source.HasBattery;

    /// <summary>Formatted GPU usage, or a clear "unavailable" message.</summary>
    public string GpuText => _source.GpuText;

    /// <summary>Formatted CPU temperature.</summary>
    public string CpuTemperatureText => _source.CpuTemperatureText;

    /// <summary>Formatted GPU temperature.</summary>
    public string GpuTemperatureText => _source.GpuTemperatureText;

    /// <summary>Timestamp of the last sample.</summary>
    public string LastUpdatedText => _source.LastUpdatedText;

    /// <summary>Sampling interval in seconds, shown in the UI.</summary>
    public string SampleIntervalText => _source.SampleIntervalText;

    /// <summary>True when any optional sensor produced a real reading.</summary>
    public bool HasAnyHardwareSensor =>
        !IsUnavailable(GpuText) || !IsUnavailable(CpuTemperatureText) || !IsUnavailable(GpuTemperatureText);

    /// <summary>
    /// Explains, once, why the optional sensors are usually absent. Shown under the
    /// hardware card so an empty panel never looks like a bug.
    /// </summary>
    public string HardwareNote =>
        "Windows only exposes GPU and thermal counters to some hardware. Values " +
        "listed as unavailable are not estimated or invented.";

    /// <inheritdoc />
    public override async Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        await _source.ActivateAsync(cancellationToken).ConfigureAwait(true);
        RaiseAll();
    }

    /// <inheritdoc />
    public override Task DeactivateAsync()
    {
        // Overview owns the sampling subscription; leaving it running keeps the
        // Home dashboard live when the user navigates back.
        return Task.CompletedTask;
    }

    private static bool IsUnavailable(string value) =>
        value.Contains("Unavailable", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("Not exposed", StringComparison.OrdinalIgnoreCase) ||
        value == "—";

    private void OnSourceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // The source raises one notification per formatted value; mirror them so
        // bindings on this screen update in step.
        OnPropertyChanged(e.PropertyName);

        switch (e.PropertyName)
        {
            case nameof(OverviewViewModel.GpuText):
            case nameof(OverviewViewModel.CpuTemperatureText):
            case nameof(OverviewViewModel.GpuTemperatureText):
                OnPropertyChanged(nameof(HasAnyHardwareSensor));
                break;
            case nameof(OverviewViewModel.NetworkStatus):
                OnPropertyChanged(nameof(IsNetworkConnected));
                break;
            default:
                break;
        }
    }

    private void RaiseAll()
    {
        foreach (string property in new[]
                 {
                     nameof(CpuText), nameof(CpuRatio), nameof(CpuAverageText), nameof(HasCpu),
                     nameof(MemoryText), nameof(MemoryRatio), nameof(MemoryDetail),
                     nameof(StorageText), nameof(StorageRatio), nameof(StorageDetail),
                     nameof(DownloadText), nameof(UploadText), nameof(NetworkStatus),
                     nameof(IsNetworkConnected), nameof(BatteryText), nameof(BatteryDetail),
                     nameof(BatteryRatio), nameof(HasBattery), nameof(GpuText),
                     nameof(CpuTemperatureText), nameof(GpuTemperatureText),
                     nameof(LastUpdatedText), nameof(HasAnyHardwareSensor),
                 })
        {
            OnPropertyChanged(property);
        }
    }
}

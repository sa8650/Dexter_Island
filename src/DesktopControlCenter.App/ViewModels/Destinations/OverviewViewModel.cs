using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>A single storage volume row.</summary>
public sealed class DiskRowViewModel
{
    /// <summary>Creates the row from a reading.</summary>
    /// <param name="metric">Volume reading.</param>
    public DiskRowViewModel(DiskMetrics metric)
    {
        ArgumentNullException.ThrowIfNull(metric);

        Name = metric.Name.TrimEnd('\\');
        Label = metric.Label;
        IsReady = metric.IsReady;
        Ratio = metric.UsageRatio ?? 0;
        UsedText = metric.IsReady ? ByteFormatter.FormatBytes(metric.UsedBytes) : "Not ready";
        TotalText = metric.IsReady ? ByteFormatter.FormatBytes(metric.TotalBytes) : "—";
        FreeText = metric.IsReady ? $"{ByteFormatter.FormatBytes(metric.FreeBytes)} free" : "Unavailable";
        UsageText = metric.UsageRatio is null ? "—" : ByteFormatter.FormatPercent(metric.UsageRatio.Value);
    }

    /// <summary>Drive root, without the trailing separator.</summary>
    public string Name { get; }

    /// <summary>Volume label.</summary>
    public string Label { get; }

    /// <summary>False when the volume could not be read.</summary>
    public bool IsReady { get; }

    /// <summary>Usage ratio 0..1.</summary>
    public double Ratio { get; }

    /// <summary>Formatted used space.</summary>
    public string UsedText { get; }

    /// <summary>Formatted capacity.</summary>
    public string TotalText { get; }

    /// <summary>Formatted free space.</summary>
    public string FreeText { get; }

    /// <summary>Formatted usage percentage.</summary>
    public string UsageText { get; }
}

/// <summary>
/// System dashboard. Presents CPU, memory, storage, network, battery and the
/// optional GPU/temperature readings, and never fabricates an unavailable value.
/// </summary>
public sealed partial class OverviewViewModel : ViewModels.ViewModelBase
{
    private readonly MonitoringService _monitoring;
    private readonly ISettingsService _settings;
    private readonly double[] _graphBuffer = new double[120];
    private CancellationTokenSource? _subscription;

    /// <summary>Creates the dashboard.</summary>
    /// <param name="monitoring">Background sampling service.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public OverviewViewModel(
        MonitoringService monitoring,
        ISettingsService settings,
        ILogger<OverviewViewModel> logger)
        : base(logger)
    {
        _monitoring = monitoring ?? throw new ArgumentNullException(nameof(monitoring));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _monitoring.MetricsUpdated += OnMetricsUpdated;
    }

    /// <summary>Raised when a new CPU history is available for the graph.</summary>
    public event EventHandler<IReadOnlyList<double>>? HistoryUpdated;

    /// <summary>Storage volumes.</summary>
    public ObservableCollection<DiskRowViewModel> Disks { get; } = [];

    /// <summary>Most recent raw snapshot, or null before the first sample.</summary>
    public SystemMetrics? LatestMetrics { get; private set; }

    /// <summary>Formatted CPU usage.</summary>
    public string CpuText
    {
        get => _cpuText;
        private set => SetProperty(ref _cpuText, value);
    }

    private string _cpuText = "—";

    /// <summary>CPU ratio 0..1 for progress indicators.</summary>
    public double CpuRatio
    {
        get => _cpuRatio;
        private set => SetProperty(ref _cpuRatio, value);
    }

    private double _cpuRatio;

    /// <summary>Average CPU usage across the retained history.</summary>
    public string CpuAverageText
    {
        get => _cpuAverageText;
        private set => SetProperty(ref _cpuAverageText, value);
    }

    private string _cpuAverageText = "No samples yet";

    /// <summary>True when a CPU reading is available.</summary>
    public bool HasCpu => _cpuRatio > 0;

    /// <summary>Formatted memory usage percentage.</summary>
    public string MemoryText
    {
        get => _memoryText;
        private set => SetProperty(ref _memoryText, value);
    }

    private string _memoryText = "—";

    /// <summary>Memory ratio 0..1.</summary>
    public double MemoryRatio
    {
        get => _memoryRatio;
        private set => SetProperty(ref _memoryRatio, value);
    }

    private double _memoryRatio;

    /// <summary>Formatted memory detail, for example <c>6.2 GB of 16.0 GB</c>.</summary>
    public string MemoryDetail
    {
        get => _memoryDetail;
        private set => SetProperty(ref _memoryDetail, value);
    }

    private string _memoryDetail = "Unavailable";

    /// <summary>Formatted available memory.</summary>
    public string MemoryAvailableText
    {
        get => _memoryAvailableText;
        private set => SetProperty(ref _memoryAvailableText, value);
    }

    private string _memoryAvailableText = "—";

    /// <summary>Formatted total storage usage percentage.</summary>
    public string StorageText
    {
        get => _storageText;
        private set => SetProperty(ref _storageText, value);
    }

    private string _storageText = "—";

    /// <summary>Storage ratio 0..1.</summary>
    public double StorageRatio
    {
        get => _storageRatio;
        private set => SetProperty(ref _storageRatio, value);
    }

    private double _storageRatio;

    /// <summary>Formatted storage detail.</summary>
    public string StorageDetail
    {
        get => _storageDetail;
        private set => SetProperty(ref _storageDetail, value);
    }

    private string _storageDetail = "Unavailable";

    /// <summary>Formatted download rate.</summary>
    public string DownloadText
    {
        get => _downloadText;
        private set => SetProperty(ref _downloadText, value);
    }

    private string _downloadText = "—";

    /// <summary>Formatted upload rate.</summary>
    public string UploadText
    {
        get => _uploadText;
        private set => SetProperty(ref _uploadText, value);
    }

    private string _uploadText = "—";

    /// <summary>Network availability description.</summary>
    public string NetworkStatus
    {
        get => _networkStatus;
        private set => SetProperty(ref _networkStatus, value);
    }

    private string _networkStatus = "No connection detected";

    /// <summary>Formatted battery percentage.</summary>
    public string BatteryText
    {
        get => _batteryText;
        private set => SetProperty(ref _batteryText, value);
    }

    private string _batteryText = "No battery";

    /// <summary>Battery charging description.</summary>
    public string BatteryDetail
    {
        get => _batteryDetail;
        private set => SetProperty(ref _batteryDetail, value);
    }

    private string _batteryDetail = string.Empty;

    /// <summary>Battery ratio 0..1.</summary>
    public double BatteryRatio
    {
        get => _batteryRatio;
        private set => SetProperty(ref _batteryRatio, value);
    }

    private double _batteryRatio;

    /// <summary>True when battery information is available.</summary>
    public bool HasBattery
    {
        get => _hasBattery;
        private set => SetProperty(ref _hasBattery, value);
    }

    private bool _hasBattery;

    /// <summary>Formatted GPU usage, or a clear "unavailable" message.</summary>
    public string GpuText
    {
        get => _gpuText;
        private set => SetProperty(ref _gpuText, value);
    }

    private string _gpuText = "Unavailable on this device";

    /// <summary>Formatted CPU temperature.</summary>
    public string CpuTemperatureText
    {
        get => _cpuTemperatureText;
        private set => SetProperty(ref _cpuTemperatureText, value);
    }

    private string _cpuTemperatureText = "Unavailable on this device";

    /// <summary>Formatted GPU temperature.</summary>
    public string GpuTemperatureText
    {
        get => _gpuTemperatureText;
        private set => SetProperty(ref _gpuTemperatureText, value);
    }

    private string _gpuTemperatureText = "Not exposed by Windows";

    /// <summary>Timestamp of the last sample.</summary>
    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetProperty(ref _lastUpdatedText, value);
    }

    private string _lastUpdatedText = "Waiting for the first sample";

    /// <summary>Sampling interval in seconds, shown in the UI.</summary>
    public string SampleIntervalText =>
        $"Every {_settings.Current.Monitor.SampleIntervalMs / 1000.0:0.#} s";

    /// <inheritdoc />
    public override async Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        _subscription ??= new CancellationTokenSource();
        _monitoring.SetSuspended(false);

        await RunGuardedAsync(
            async ct =>
            {
                SystemMetrics metrics = await _monitoring.SampleNowAsync(ct).ConfigureAwait(true);
                Apply(metrics);
            },
            "Could not read hardware metrics.",
            cancellationToken).ConfigureAwait(true);
    }

    /// <inheritdoc />
    public override Task DeactivateAsync()
    {
        _monitoring.SetSuspended(true);
        return Task.CompletedTask;
    }

    /// <summary>Takes an immediate sample on demand.</summary>
    [RelayCommand]
    private Task Refresh() => ActivateAsync();

    private void OnMetricsUpdated(object? sender, SystemMetrics metrics)
    {
        Application? app = Application.Current;
        if (app is null || app.Dispatcher.CheckAccess())
        {
            Apply(metrics);
            return;
        }

        app.Dispatcher.BeginInvoke(() => Apply(metrics));
    }

    private void Apply(SystemMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        // Exposed so the Home dashboard can render the same live snapshot without
        // duplicating any parsing. This is the only place metrics are formatted
        // into display strings.
        LatestMetrics = metrics;
        OnPropertyChanged(nameof(LatestMetrics));

        CpuText = metrics.CpuUsagePercent is null ? "—" : $"{metrics.CpuUsagePercent.Value:0}%";
        CpuRatio = metrics.CpuUsagePercent is null ? 0 : metrics.CpuUsagePercent.Value / 100.0;
        OnPropertyChanged(nameof(HasCpu));

        MemoryRatio = metrics.MemoryUsageRatio ?? 0;
        MemoryText = metrics.MemoryUsageRatio is null ? "—" : ByteFormatter.FormatPercent(metrics.MemoryUsageRatio.Value);
        MemoryDetail = metrics.MemoryTotalBytes is { } total && metrics.MemoryUsedBytes is { } used
            ? $"{ByteFormatter.FormatBytes(used)} of {ByteFormatter.FormatBytes(total)}"
            : "Unavailable";
        MemoryAvailableText = metrics.MemoryAvailableResolved is { } available
            ? $"{ByteFormatter.FormatBytes(available)} available"
            : "—";

        StorageRatio = metrics.StorageUsageRatio ?? 0;
        StorageText = metrics.StorageUsageRatio is null ? "—" : ByteFormatter.FormatPercent(metrics.StorageUsageRatio.Value);
        StorageDetail = metrics.StorageTotalBytes is { } storageTotal && metrics.StorageFreeBytes is { } free
            ? $"{ByteFormatter.FormatBytes(storageTotal - free)} of {ByteFormatter.FormatBytes(storageTotal)}"
            : "Unavailable";

        DownloadText = metrics.Network.DownloadBytesPerSecond is { } down
            ? ByteFormatter.FormatRate(down)
            : "—";
        UploadText = metrics.Network.UploadBytesPerSecond is { } up
            ? ByteFormatter.FormatRate(up)
            : "—";
        NetworkStatus = metrics.Network.IsConnected ? "Connected" : "No connection detected";

        HasBattery = metrics.Battery?.IsAvailable == true;
        if (metrics.Battery is { IsAvailable: true } battery)
        {
            BatteryRatio = (battery.Percent ?? 0) / 100.0;
            BatteryText = battery.Percent is null ? "—" : $"{battery.Percent.Value:0}%";
            BatteryDetail = battery.IsCharging
                ? "Charging"
                : battery.RemainingTime is { } remaining
                    ? $"{remaining.Hours}h {remaining.Minutes}m remaining"
                    : "On battery";
        }
        else
        {
            BatteryRatio = 0;
            BatteryText = "No battery";
            BatteryDetail = "Desktop power";
        }

        GpuText = metrics.GpuUsagePercent is null
            ? "Unavailable on this device"
            : $"{metrics.GpuUsagePercent.Value:0}%";

        CpuTemperatureText = metrics.CpuTemperatureCelsius is null
            ? "Unavailable on this device"
            : $"{metrics.CpuTemperatureCelsius.Value:0} °C";

        GpuTemperatureText = metrics.GpuTemperatureCelsius is null
            ? "Not exposed by Windows"
            : $"{metrics.GpuTemperatureCelsius.Value:0} °C";

        LastUpdatedText = $"Updated {metrics.CapturedAt.ToLocalTime():HH:mm:ss}";

        double? average = _monitoring.History.Average();
        CpuAverageText = average is null ? "No samples yet" : $"{average.Value:0}% average";

        PublishHistory();
    }

    private void PublishHistory()
    {
        int written = _monitoring.History.CopyTo(_graphBuffer);
        if (written < 2)
        {
            return;
        }

        double[] copy = new double[written];
        Array.Copy(_graphBuffer, copy, written);
        HistoryUpdated?.Invoke(this, copy);
    }
}

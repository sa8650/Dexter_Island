using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Background sampler that periodically captures <see cref="SystemMetrics"/>.
/// </summary>
/// <remarks>
/// <para>
/// Sampling runs on a configurable interval (never faster than once per second)
/// and uses a periodic timer rather than a busy loop, so an idle application
/// costs almost no CPU. Sampling is paused when the panel is collapsed and the
/// user has disabled background monitoring.
/// </para>
/// <para>
/// The service never touches the UI thread: consumers marshal updates themselves.
/// </para>
/// </remarks>
public sealed class MonitoringService : IHostedService, IDisposable
{
    private readonly MetricsAggregator _aggregator;
    private readonly ISettingsService _settings;
    private readonly ILogger<MonitoringService> _logger;
    private readonly SemaphoreSlim _samplingLock = new(1, 1);
    private readonly CancellationTokenSource _stopping = new();

    private MetricsHistory _history;
    private System.Threading.Timer? _timer;
    private int _intervalMs;
    private MetricsAggregator.SamplingOptions _options;
    private bool _suspended;
    private bool _disposed;

    /// <summary>Creates the service.</summary>
    /// <param name="aggregator">Metric aggregator.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public MonitoringService(
        MetricsAggregator aggregator,
        ISettingsService settings,
        ILogger<MonitoringService> logger)
    {
        _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        MonitorSettings monitor = settings.Current.Monitor;
        _history = new MetricsHistory(monitor.HistoryLength);
        _intervalMs = ClampInterval(monitor.SampleIntervalMs);
        _options = BuildOptions(monitor);
    }

    /// <summary>Raised after a new sample has been captured.</summary>
    public event EventHandler<SystemMetrics>? MetricsUpdated;

    /// <summary>Ring buffer of CPU samples for the graph.</summary>
    public MetricsHistory History => _history;

    /// <summary>Most recent sample, or <see cref="SystemMetrics.Empty"/>.</summary>
    public SystemMetrics Latest { get; private set; } = SystemMetrics.Empty;

    /// <summary>Effective sampling interval in milliseconds.</summary>
    public int IntervalMs => _intervalMs;

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _intervalMs = ClampInterval(_settings.Current.Monitor.SampleIntervalMs);
        _options = BuildOptions(_settings.Current.Monitor);
        _history = new MetricsHistory(_settings.Current.Monitor.HistoryLength);

        _timer = new System.Threading.Timer(OnTimerTick, null, TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(_intervalMs));
        _logger.LogInformation("Monitoring started with a {Interval} ms interval.", _intervalMs);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_timer is not null)
        {
            await _timer.DisposeAsync().ConfigureAwait(false);
            _timer = null;
        }

        await _stopping.CancelAsync().ConfigureAwait(false);
        _logger.LogInformation("Monitoring stopped.");
    }

    /// <summary>Applies new monitor settings without restarting the application.</summary>
    /// <param name="monitor">Updated settings.</param>
    public void ApplySettings(MonitorSettings monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);

        _intervalMs = ClampInterval(monitor.SampleIntervalMs);
        _options = BuildOptions(monitor);

        if (_history.Capacity != Math.Clamp(monitor.HistoryLength, 10, 240))
        {
            _history = new MetricsHistory(monitor.HistoryLength);
        }

        if (_timer is not null)
        {
            _timer.Change(TimeSpan.FromMilliseconds(_intervalMs), TimeSpan.FromMilliseconds(_intervalMs));
        }
    }

    /// <summary>
    /// Suspends or resumes sampling. Used when the panel is collapsed and the
    /// user asked not to monitor in the background.
    /// </summary>
    /// <param name="suspended">True to stop sampling.</param>
    public void SetSuspended(bool suspended)
    {
        if (_suspended == suspended)
        {
            return;
        }

        _suspended = suspended;
        _logger.LogDebug("Monitoring suspended state changed to {Suspended}.", suspended);
    }

    /// <summary>Takes an immediate sample regardless of the timer.</summary>
    /// <param name="cancellationToken">Cancels the sample.</param>
    public async Task<SystemMetrics> SampleNowAsync(CancellationToken cancellationToken = default)
    {
        if (!await _samplingLock.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            // A sample is already in flight; reuse the previous result instead of
            // queueing work the UI cannot display anyway.
            return Latest;
        }

        try
        {
            SystemMetrics metrics = await Task.Run(
                () => _aggregator.Capture(_options, cancellationToken), cancellationToken).ConfigureAwait(false);

            Latest = metrics;
            _history.Add(metrics.CpuUsagePercent);
            MetricsUpdated?.Invoke(this, metrics);
            return metrics;
        }
        catch (OperationCanceledException)
        {
            return Latest;
        }
        finally
        {
            _samplingLock.Release();
        }
    }

    private async void OnTimerTick(object? state)
    {
        if (_disposed || _stopping.IsCancellationRequested)
        {
            return;
        }

        if (_suspended && !_settings.Current.Monitor.MonitorWhileCollapsed)
        {
            return;
        }

        try
        {
            await SampleNowAsync(_stopping.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ObjectDisposedException)
        {
            // The service is shutting down; nothing to report.
        }
    }

    private static int ClampInterval(int milliseconds) =>
        Math.Clamp(milliseconds, Core.Common.SettingsValidator.MinSampleIntervalMs, Core.Common.SettingsValidator.MaxSampleIntervalMs);

    private static MetricsAggregator.SamplingOptions BuildOptions(MonitorSettings monitor) =>
        new(monitor.IncludeDiskActivity, monitor.IncludeGpu, monitor.IncludeTemperatures);

    /// <summary>Stops the timer and releases the sampling lock.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer?.Dispose();
        _stopping.Dispose();
        _samplingLock.Dispose();
    }
}

using System.Diagnostics;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// CPU utilisation from the <c>Processor Information</c> performance counter set.
/// </summary>
/// <remarks>
/// <para>
/// <c>% Processor Utility</c> is preferred because it reflects frequency scaling
/// the way Task Manager does. <c>% Processor Time</c> is used as a fallback on
/// machines where the utility counter is missing.
/// </para>
/// <para>
/// Performance counters need two readings, so the provider warms up on the first
/// call. Creating counters is comparatively expensive, so they are created once
/// and disposed with the provider.
/// </para>
/// </remarks>
public sealed class WindowsCpuUsageProvider : ICpuUsageProvider, IDisposable
{
    private readonly ILogger<WindowsCpuUsageProvider> _logger;
    private PerformanceCounter? _utilityCounter;
    private PerformanceCounter? _timeCounter;
    private bool _warmedUp;
    private bool _disposed;

    /// <summary>Creates the provider.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsCpuUsageProvider(ILogger<WindowsCpuUsageProvider> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        IsSupported = OperatingSystem.IsWindows();
    }

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public double? ReadPercent(CancellationToken cancellationToken = default)
    {
        if (!IsSupported || _disposed)
        {
            return null;
        }

        try
        {
            EnsureCounters();

            PerformanceCounter? counter = _utilityCounter ?? _timeCounter;
            if (counter is null)
            {
                return null;
            }

            double value = counter.NextValue();

            // The first reading of a counter is always zero; report unavailable
            // rather than a misleading 0%.
            if (!_warmedUp)
            {
                _warmedUp = true;
                return null;
            }

            return Math.Clamp(value, 0, 100);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException
                                       or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            _logger.LogDebug(ex, "CPU counter unavailable; reporting no reading.");
            DisposeCounters();
            return null;
        }
    }

    private void EnsureCounters()
    {
        if (_utilityCounter is not null || _timeCounter is not null)
        {
            return;
        }

        try
        {
            _utilityCounter = new PerformanceCounter(
                "Processor Information",
                "% Processor Utility",
                "_Total",
                readOnly: true);
            _ = _utilityCounter.NextValue();
            return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _logger.LogInformation("Processor Utility counter is unavailable; falling back to Processor Time.");
            _utilityCounter?.Dispose();
            _utilityCounter = null;
        }

        _timeCounter = new PerformanceCounter(
            "Processor Information", "% Processor Time", "_Total", readOnly: true);
        _ = _timeCounter.NextValue();
    }

    private void DisposeCounters()
    {
        _utilityCounter?.Dispose();
        _timeCounter?.Dispose();
        _utilityCounter = null;
        _timeCounter = null;
        _warmedUp = false;
    }

    /// <summary>Disposes the performance counters.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeCounters();
    }
}

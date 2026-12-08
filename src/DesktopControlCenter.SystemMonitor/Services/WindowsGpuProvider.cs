using System.Diagnostics;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// GPU utilisation from the <c>GPU Engine</c> performance counter set.
/// </summary>
/// <remarks>
/// Windows exposes one <c>Utilization Percentage</c> instance per engine per
/// process. Summing them and clamping to 100 approximates the "3D" figure shown
/// by Task Manager. The counter set does not exist on every GPU driver, so the
/// provider reports unavailable rather than inventing a number.
/// </remarks>
public sealed class WindowsGpuProvider : IGpuProvider, IDisposable
{
    private const string CategoryName = "GPU Engine";
    private const string CounterName = "Utilization Percentage";

    private readonly ILogger<WindowsGpuProvider> _logger;
    private PerformanceCounterCategory? _category;
    private string[]? _instanceNames;
    private DateTimeOffset _lastInstanceRefresh = DateTimeOffset.MinValue;
    private bool _supported;
    private bool _probed;
    private bool _disposed;

    /// <summary>Creates the provider.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsGpuProvider(ILogger<WindowsGpuProvider> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        IsSupported = OperatingSystem.IsWindows();
    }

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public double? ReadPercent()
    {
        if (!IsSupported || _disposed)
        {
            return null;
        }

        if (!_probed)
        {
            Probe();
            if (!_supported)
            {
                return null;
            }
        }

        try
        {
            if (_category is null)
            {
                return null;
            }

            if (_instanceNames is null || DateTimeOffset.UtcNow - _lastInstanceRefresh > TimeSpan.FromMinutes(1))
            {
                _instanceNames = _category.GetInstanceNames();
                _lastInstanceRefresh = DateTimeOffset.UtcNow;
            }

            if (_instanceNames.Length == 0)
            {
                return null;
            }

            double total = 0;
            bool anyReading = false;

            foreach (string instance in _instanceNames)
            {
                // Only the "engtype_3D" engines are summed; copy engines would
                // double-count the same work.
                if (!instance.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using PerformanceCounter counter = new(_category.CategoryName, CounterName, instance, readOnly: true);
                total += counter.NextValue();
                anyReading = true;
            }

            return anyReading ? Math.Clamp(total, 0, 100) : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                       or PlatformNotSupportedException or UnauthorizedAccessException)
        {
            _logger.LogDebug(ex, "GPU counter became unavailable.");
            _supported = false;
            return null;
        }
    }

    private void Probe()
    {
        _probed = true;
        try
        {
            if (!PerformanceCounterCategory.Exists(CategoryName))
            {
                _logger.LogInformation("No GPU Engine counter set is present; GPU usage will be shown as unavailable.");
                _supported = false;
                return;
            }

            _category = new PerformanceCounterCategory(CategoryName);
            _supported = _category.GetInstanceNames().Length > 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                       or PlatformNotSupportedException or UnauthorizedAccessException)
        {
            _logger.LogInformation(ex, "GPU performance counters could not be opened.");
            _supported = false;
        }
    }

    /// <summary>Releases cached category state.</summary>
    public void Dispose() => _disposed = true;
}

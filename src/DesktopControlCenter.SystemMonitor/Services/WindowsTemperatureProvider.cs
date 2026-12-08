using System.Management;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// CPU temperature from the ACPI thermal zone WMI class, when the firmware
/// exposes it.
/// </summary>
/// <remarks>
/// <para>
/// <c>MSAcpi_ThermalZoneTemperature</c> is optional: many laptops do not publish
/// it, and it requires an elevated context on some machines. When it is missing
/// or unreadable, the dashboard shows "Unavailable" instead of a guess.
/// </para>
/// <para>
/// Values are returned in tenths of a Kelvin and converted to Celsius.
/// </para>
/// </remarks>
public sealed class WindowsTemperatureProvider : ITemperatureProvider
{
    /// <summary>Offset used to convert Kelvin to Celsius.</summary>
    public const double KelvinOffset = 273.15;

    private readonly ILogger<WindowsTemperatureProvider> _logger;
    private bool _probed;
    private bool _available;

    /// <summary>Creates the provider.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsTemperatureProvider(ILogger<WindowsTemperatureProvider> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        IsSupported = OperatingSystem.IsWindows();
    }

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public double? ReadCpuCelsius()
    {
        if (!IsSupported)
        {
            return null;
        }

        if (!_probed)
        {
            Probe();
        }

        if (!_available)
        {
            return null;
        }

        try
        {
            using ManagementObjectSearcher searcher = new(
                "root\\WMI",
                "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");

            double highest = double.MinValue;
            foreach (ManagementBaseObject zone in searcher.Get())
            {
                using (zone)
                {
                    if (zone["CurrentTemperature"] is not uint tenthsKelvin || tenthsKelvin == 0)
                    {
                        continue;
                    }

                    double celsius = KelvinTenthsToCelsius(tenthsKelvin);
                    if (IsPlausible(celsius))
                    {
                        highest = Math.Max(highest, celsius);
                    }
                }
            }

            return highest == double.MinValue ? null : Math.Round(highest, 1);
        }
        catch (ManagementException ex)
        {
            _logger.LogDebug(ex, "ACPI thermal zone query failed.");
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogDebug("ACPI thermal zone query requires elevated access on this machine.");
            return null;
        }
    }

    /// <inheritdoc />
    public double? ReadGpuCelsius()
    {
        // Windows exposes no general, reliable GPU temperature API. Reporting
        // unavailable is the correct behaviour; see docs/FEATURES.md.
        return null;
    }

    /// <summary>Converts a tenths-of-Kelvin ACPI value to Celsius.</summary>
    /// <param name="tenthsKelvin">Raw ACPI value.</param>
    public static double KelvinTenthsToCelsius(uint tenthsKelvin) =>
        (tenthsKelvin / 10.0) - KelvinOffset;

    /// <summary>Rejects physically implausible sensor readings and error sentinels.</summary>
    /// <param name="celsius">Candidate temperature.</param>
    public static bool IsPlausible(double celsius) =>
        !double.IsNaN(celsius) && celsius is > -20 and < 110;

    private void Probe()
    {
        _probed = true;
        try
        {
            using ManagementObjectSearcher searcher = new("root\\WMI", "SELECT * FROM MSAcpi_ThermalZoneTemperature");
            using ManagementObjectCollection results = searcher.Get();
            _available = results.Count > 0;
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            _available = false;
        }

        _logger.LogInformation(
            "ACPI thermal zone support: {Available}.",
            _available ? "available" : "not available (temperature will be shown as unavailable)");
    }
}

using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Battery state from <see cref="System.Windows.Forms.SystemInformation"/>.
/// </summary>
/// <remarks>
/// This type is isolated behind <see cref="IBatteryProvider"/> and only reads on
/// demand; a desktop machine without a battery reports
/// <see cref="BatteryMetrics.Unavailable"/>.
/// </remarks>
public sealed class WindowsBatteryProvider : IBatteryProvider
{
    /// <summary>Creates the provider.</summary>
    public WindowsBatteryProvider() => IsSupported = OperatingSystem.IsWindows();

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public BatteryMetrics? Read()
    {
        if (!IsSupported)
        {
            return null;
        }

        try
        {
            System.Windows.Forms.PowerStatus status = System.Windows.Forms.SystemInformation.PowerStatus;
            if (status.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery))
            {
                return BatteryMetrics.Unavailable;
            }

            float percent = status.BatteryLifePercent;
            bool charging = status.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;

            double? percentValue = percent is >= 0 and <= 1 ? Math.Round(percent * 100, 0) : null;

            TimeSpan? remaining = status.BatteryLifeRemaining > 0
                ? TimeSpan.FromSeconds(status.BatteryLifeRemaining)
                : null;

            return new BatteryMetrics(percentValue, charging, remaining, IsAvailable: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException)
        {
            return BatteryMetrics.Unavailable;
        }
    }
}

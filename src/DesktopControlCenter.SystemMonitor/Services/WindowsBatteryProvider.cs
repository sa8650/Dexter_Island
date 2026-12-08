using System.Runtime.InteropServices;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Battery state from the Win32 <c>GetSystemPowerStatus</c> API.
/// </summary>
/// <remarks>
/// A desktop machine without a battery returns
/// <see cref="BatteryMetrics.Unavailable"/>; the dashboard then shows
/// "No battery" rather than a fabricated percentage.
/// </remarks>
public sealed class WindowsBatteryProvider : IBatteryProvider
{
    private const byte BatteryFlagNoSystemBattery = 128;
    private const byte BatteryFlagUnknown = 255;
    private const byte AcLineOnline = 1;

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

        SystemPowerStatus status = default;
        if (!GetSystemPowerStatus(ref status))
        {
            return null;
        }

        if ((status.BatteryFlag & BatteryFlagNoSystemBattery) != 0)
        {
            return BatteryMetrics.Unavailable;
        }

        double? percent = status.BatteryLifePercent == BatteryFlagUnknown
            ? null
            : Math.Clamp(status.BatteryLifePercent, (byte)0, (byte)100);

        bool charging = status.AcLineStatus == AcLineOnline;

        TimeSpan? remaining = status.BatteryLifeTime >= 0
            ? TimeSpan.FromSeconds(status.BatteryLifeTime)
            : null;

        return new BatteryMetrics(percent, charging, remaining, IsAvailable: true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(ref SystemPowerStatus status);
}

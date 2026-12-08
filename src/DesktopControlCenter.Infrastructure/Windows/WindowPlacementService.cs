using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Multi-monitor, work-area aware placement.
/// </summary>
/// <remarks>
/// All arithmetic is performed in device-independent units so the pill is
/// positioned correctly on mixed-DPI desktops. A manual drag position is only
/// accepted when enough of the panel remains visible on an attached display.
/// </remarks>
public sealed class WindowPlacementService : IWindowPlacementService
{
    /// <summary>How much of the panel must remain on screen for a drag position to be accepted.</summary>
    public const double MinimumVisiblePixels = 96;

    /// <inheritdoc />
    public int ScreenCount => Math.Max(1, MonitorInfo.GetAll().Count);

    /// <inheritdoc />
    public (double Left, double Top) GetPosition(
        double width,
        double height,
        PanelAnchor anchor,
        int monitorIndex,
        double edgeMargin)
    {
        IReadOnlyList<MonitorArea> monitors = MonitorInfo.GetAll();
        if (monitors.Count == 0)
        {
            return (0, 0);
        }

        MonitorArea monitor = monitors[Math.Clamp(monitorIndex, 0, monitors.Count - 1)];
        (double areaLeft, double areaTop, double areaWidth, double areaHeight) = monitor.WorkAreaInDips;
        double margin = Math.Max(0, edgeMargin);
        double centeredLeft = areaLeft + Math.Max(0, (areaWidth - width) / 2);

        return anchor switch
        {
            PanelAnchor.TopLeft => (areaLeft + margin, areaTop + margin),
            PanelAnchor.TopRight => (areaLeft + areaWidth - width - margin, areaTop + margin),
            PanelAnchor.BottomCenter => (centeredLeft, areaTop + areaHeight - height - margin),
            _ => (centeredLeft, areaTop + margin),
        };
    }

    /// <inheritdoc />
    public (double Left, double Top)? ClampToVisibleScreen(double left, double top, double width, double height)
    {
        if (!double.IsFinite(left) || !double.IsFinite(top) || width <= 0 || height <= 0)
        {
            return null;
        }

        foreach (MonitorArea monitor in MonitorInfo.GetAll())
        {
            (double areaLeft, double areaTop, double areaWidth, double areaHeight) = monitor.WorkAreaInDips;
            double areaRight = areaLeft + areaWidth;
            double areaBottom = areaTop + areaHeight;

            bool horizontallyVisible =
                left + width - MinimumVisiblePixels > areaLeft &&
                left + MinimumVisiblePixels < areaRight;

            bool verticallyVisible =
                top + MinimumVisiblePixels > areaTop &&
                top < areaBottom;

            if (!horizontallyVisible || !verticallyVisible)
            {
                continue;
            }

            double clampedLeft = Math.Clamp(left, areaLeft, Math.Max(areaLeft, areaRight - width));
            double clampedTop = Math.Clamp(top, areaTop, Math.Max(areaTop, areaBottom - height));
            return (clampedLeft, clampedTop);
        }

        return null;
    }
}

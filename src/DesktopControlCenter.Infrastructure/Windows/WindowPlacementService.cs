using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Multi-monitor, work-area aware placement.
/// </summary>
/// <remarks>
/// <see cref="Screen"/> reports physical pixels, while WPF window coordinates are
/// device-independent units. Every screen rectangle is therefore divided by that
/// monitor's DPI scale before it is returned, which keeps the pill correctly
/// placed on a mixed-DPI desktop.
/// </remarks>
public sealed class WindowPlacementService : IWindowPlacementService
{
    /// <summary>How much of the panel must stay on screen for a drag position to be accepted.</summary>
    public const double MinimumVisiblePixels = 96;

    /// <inheritdoc />
    public int ScreenCount => Screen.AllScreens.Length;

    /// <inheritdoc />
    public (double Left, double Top) GetPosition(
        double width,
        double height,
        PanelAnchor anchor,
        int monitorIndex,
        double edgeMargin)
    {
        Screen screen = ResolveScreen(monitorIndex);
        double scale = GetDpiScale(screen);
        Rect workArea = ToDeviceIndependentUnits(screen.WorkingArea, scale);
        double margin = Math.Max(0, edgeMargin);

        double centeredLeft = workArea.Left + Math.Max(0, (workArea.Width - width) / 2);

        return anchor switch
        {
            PanelAnchor.TopLeft => (workArea.Left + margin, workArea.Top + margin),
            PanelAnchor.TopRight => (workArea.Right - width - margin, workArea.Top + margin),
            PanelAnchor.BottomCenter => (centeredLeft, workArea.Bottom - height - margin),
            _ => (centeredLeft, workArea.Top + margin),
        };
    }

    /// <inheritdoc />
    public (double Left, double Top)? ClampToVisibleScreen(double left, double top, double width, double height)
    {
        if (double.IsNaN(left) || double.IsNaN(top) || double.IsInfinity(left) || double.IsInfinity(top))
        {
            return null;
        }

        foreach (Screen screen in Screen.AllScreens)
        {
            Rect workArea = ToDeviceIndependentUnits(screen.WorkingArea, GetDpiScale(screen));

            bool horizontallyVisible =
                left + width - MinimumVisiblePixels > workArea.Left &&
                left + MinimumVisiblePixels < workArea.Right;

            bool verticallyVisible =
                top + MinimumVisiblePixels > workArea.Top &&
                top < workArea.Bottom;

            if (horizontallyVisible && verticallyVisible)
            {
                // Snap fully into the work area so a drag can never leave the
                // panel half outside the usable desktop.
                double clampedLeft = Math.Clamp(left, workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
                double clampedTop = Math.Clamp(top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));
                return (clampedLeft, clampedTop);
            }
        }

        return null;
    }

    private static Screen ResolveScreen(int monitorIndex)
    {
        Screen[] screens = Screen.AllScreens;
        if (screens.Length == 0)
        {
            throw new InvalidOperationException("No display is available.");
        }

        if (monitorIndex >= 0 && monitorIndex < screens.Length)
        {
            return screens[monitorIndex];
        }

        return Screen.PrimaryScreen ?? screens[0];
    }

    private static Rect ToDeviceIndependentUnits(System.Drawing.Rectangle rectangle, double scale) =>
        new(
            rectangle.X / scale,
            rectangle.Y / scale,
            rectangle.Width / scale,
            rectangle.Height / scale);

    /// <summary>
    /// Returns the effective DPI scale of a monitor, falling back to 1.0 when the
    /// per-monitor DPI API is unavailable.
    /// </summary>
    /// <param name="screen">Screen to query.</param>
    public static double GetDpiScale(Screen screen)
    {
        try
        {
            // Resolve an HMONITOR from the centre of the screen's bounds, then ask
            // Shcore for that monitor's effective DPI (MDT_EFFECTIVE_DPI = 0).
            var point = new NativePoint
            {
                X = screen.Bounds.Left + (screen.Bounds.Width / 2),
                Y = screen.Bounds.Top + (screen.Bounds.Height / 2),
            };

            IntPtr monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero)
            {
                return 1.0;
            }

            if (GetDpiForMonitor(monitor, 0, out uint dpiX, out _) == 0 && dpiX > 0)
            {
                return dpiX / 96.0;
            }
        }
        catch (DllNotFoundException)
        {
            // Pre-Windows 8.1: fall back to the system DPI.
        }
        catch (EntryPointNotFoundException)
        {
        }

        return 1.0;
    }

    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("User32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("Shcore.dll", ExactSpelling = true)]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}

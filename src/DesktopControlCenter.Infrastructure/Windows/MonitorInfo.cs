using System.Runtime.InteropServices;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>Work area of a single display, expressed in physical pixels.</summary>
/// <param name="DeviceName">Device name such as <c>\\.\DISPLAY1</c>.</param>
/// <param name="Bounds">Full monitor rectangle.</param>
/// <param name="WorkArea">Monitor rectangle minus taskbars and docked app bars.</param>
/// <param name="DpiScale">Effective DPI scale relative to 96 DPI.</param>
/// <param name="IsPrimary">True for the primary display.</param>
public sealed record MonitorArea(
    string DeviceName,
    NativeRect Bounds,
    NativeRect WorkArea,
    double DpiScale,
    bool IsPrimary)
{
    /// <summary>Work area converted to device-independent units.</summary>
    public (double Left, double Top, double Width, double Height) WorkAreaInDips =>
        (WorkArea.Left / DpiScale, WorkArea.Top / DpiScale, WorkArea.Width / DpiScale, WorkArea.Height / DpiScale);
}

/// <summary>A Win32 rectangle in physical pixels.</summary>
/// <param name="Left">Left edge.</param>
/// <param name="Top">Top edge.</param>
/// <param name="Right">Right edge.</param>
/// <param name="Bottom">Bottom edge.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct NativeRect(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Total width.</summary>
    public int Width => Right - Left;

    /// <summary>Total height.</summary>
    public int Height => Bottom - Top;
}

/// <summary>
/// Enumerates displays, their work areas and their DPI scale through Win32.
/// </summary>
/// <remarks>
/// Implemented with <c>EnumDisplayMonitors</c>, <c>GetMonitorInfo</c> and
/// <c>GetDpiForMonitor</c> rather than Windows Forms, which keeps the
/// infrastructure project free of a second UI framework and avoids type
/// ambiguity with WPF.
/// </remarks>
public static class MonitorInfo
{
    private const uint MonitorInfoPrimary = 0x00000001;
    private const int MdtEffectiveDpi = 0;

    /// <summary>Returns every attached display, primary first.</summary>
    public static IReadOnlyList<MonitorArea> GetAll()
    {
        List<MonitorArea> monitors = [];

        bool Callback(IntPtr handle, IntPtr hdc, IntPtr rect, IntPtr data)
        {
            MonitorArea? area = Describe(handle);
            if (area is not null)
            {
                monitors.Add(area);
            }

            return true;
        }

        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, Callback, IntPtr.Zero);
        }
        catch (DllNotFoundException)
        {
            return monitors;
        }
        catch (EntryPointNotFoundException)
        {
            return monitors;
        }

        return monitors
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DeviceName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the display containing the given physical point, or the primary display.</summary>
    /// <param name="x">Physical X coordinate.</param>
    /// <param name="y">Physical Y coordinate.</param>
    public static MonitorArea? FromPoint(int x, int y)
    {
        try
        {
            IntPtr handle = MonitorFromPoint(new NativePoint { X = x, Y = y }, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (handle == IntPtr.Zero)
            {
                IReadOnlyList<MonitorArea> all = GetAll();
                return all.Count == 0 ? null : all[0];
            }

            return Describe(handle);
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Builds a description of one monitor handle.</summary>
    /// <param name="handle">Monitor handle.</param>
    public static MonitorArea? Describe(IntPtr handle)
    {
        MonitorInfoEx info = new() { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfo(handle, ref info))
        {
            return null;
        }

        return new MonitorArea(
            info.szDevice ?? string.Empty,
            new NativeRect(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom),
            new NativeRect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right, info.rcWork.Bottom),
            GetScale(handle),
            (info.dwFlags & MonitorInfoPrimary) != 0);
    }

    private static double GetScale(IntPtr handle)
    {
        try
        {
            if (GetDpiForMonitor(handle, MdtEffectiveDpi, out uint dpiX, out _) == 0 && dpiX > 0)
            {
                return dpiX / 96.0;
            }
        }
        catch (DllNotFoundException)
        {
        }
        catch (EntryPointNotFoundException)
        {
        }

        return 1.0;
    }

    private delegate bool MonitorEnumProcedure(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectStruct
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public NativeRectStruct rcMonitor;
        public NativeRectStruct rcWork;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string? szDevice;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc, IntPtr clip, MonitorEnumProcedure callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("Shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}

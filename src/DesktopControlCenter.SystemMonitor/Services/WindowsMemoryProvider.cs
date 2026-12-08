using System.Runtime.InteropServices;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Physical memory usage from <c>GlobalMemoryStatusEx</c>.
/// </summary>
/// <remarks>
/// <see cref="MemoryStatusEx.ullTotalPhys"/> is installed memory and
/// <see cref="MemoryStatusEx.ullAvailPhys"/> is memory available to processes.
/// Used memory is the difference, which is how Windows itself defines it.
/// </remarks>
public sealed class WindowsMemoryProvider : IMemoryProvider
{
    /// <summary>Creates the provider.</summary>
    public WindowsMemoryProvider() => IsSupported = OperatingSystem.IsWindows();

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public (long TotalBytes, long UsedBytes, long AvailableBytes)? Read()
    {
        if (!IsSupported)
        {
            return null;
        }

        MemoryStatusEx status = new() { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status) || status.ullTotalPhys == 0)
        {
            return null;
        }

        long total = (long)status.ullTotalPhys;
        long available = (long)Math.Min(status.ullAvailPhys, status.ullTotalPhys);
        long used = Math.Max(0, total - available);

        return (total, used, available);
    }

    /// <summary>
    /// Converts a raw provider result into a <see cref="SystemMetrics"/> memory
    /// triple, returned separately so the mapping is unit-testable.
    /// </summary>
    /// <param name="totalBytes">Installed memory.</param>
    /// <param name="availableBytes">Memory available to processes.</param>
    public static (long Total, long Used, long Available) ComputeUsage(long totalBytes, long availableBytes)
    {
        long total = Math.Max(0, totalBytes);
        long available = Math.Clamp(availableBytes, 0, total);
        return (total, total - available, available);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}

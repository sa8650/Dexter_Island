using System.IO;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>Reads fixed and removable volume capacity through <see cref="DriveInfo"/>.</summary>
public sealed class WindowsDiskProvider : IDiskProvider
{
    private readonly ILogger<WindowsDiskProvider> _logger;

    /// <summary>Creates the provider.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsDiskProvider(ILogger<WindowsDiskProvider> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        IsSupported = OperatingSystem.IsWindows();
    }

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public IReadOnlyList<DiskMetrics> Read(CancellationToken cancellationToken = default)
    {
        if (!IsSupported)
        {
            return [];
        }

        List<DiskMetrics> results = [];

        DriveInfo[] drives;
        try
        {
            drives = DriveInfo.GetDrives();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "The drive list could not be read.");
            return results;
        }

        foreach (DriveInfo drive in drives)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable))
            {
                continue;
            }

            try
            {
                if (!drive.IsReady)
                {
                    results.Add(new DiskMetrics(drive.Name, string.Empty, 0, 0, IsReady: false));
                    continue;
                }

                results.Add(new DiskMetrics(
                    drive.Name,
                    SafeLabel(drive),
                    drive.TotalSize,
                    drive.AvailableFreeSpace,
                    IsReady: true));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A volume can vanish between enumeration and inspection.
                results.Add(new DiskMetrics(drive.Name, string.Empty, 0, 0, IsReady: false));
            }
        }

        return results;
    }

    private static string SafeLabel(DriveInfo drive)
    {
        try
        {
            return drive.VolumeLabel ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }
}

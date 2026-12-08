using System.ComponentModel;
using System.Diagnostics;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Launches files, folders, programs and web addresses through the Windows shell.
/// </summary>
/// <remarks>
/// <para>
/// The launcher never runs a shell command string. Program targets are started
/// with <see cref="ProcessStartInfo"/> and <c>UseShellExecute</c>; paths and URLs
/// are validated by <see cref="PathSafety"/> first.
/// </para>
/// <para>
/// Only targets the user explicitly added, or that were discovered from a
/// trusted Start Menu location, can reach this service. Search input alone can
/// never create a launch request.
/// </para>
/// </remarks>
public sealed class WindowsProcessLauncher : IProcessLauncher
{
    private readonly ILogger<WindowsProcessLauncher> _logger;

    /// <summary>Creates the launcher.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsProcessLauncher(ILogger<WindowsProcessLauncher> logger) =>
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public OperationResult<bool> Launch(LauncherItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Kind switch
        {
            LauncherItemKind.Website => Open(item.Target, LauncherItemKind.Website),
            LauncherItemKind.Folder => Open(item.Target, LauncherItemKind.Folder),
            _ => Open(item.Target, item.Kind),
        };
    }

    /// <inheritdoc />
    public OperationResult<bool> Open(string target, LauncherItemKind kind)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        OperationResult<bool> validation = kind == LauncherItemKind.Website
            ? PathSafety.ValidateWebUrl(target)
            : PathSafety.ValidateFilePath(target);

        if (!validation.IsSuccess)
        {
            _logger.LogWarning("Refused to open a target: {Reason}", validation.Error);
            return validation;
        }

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = target.Trim(),
                UseShellExecute = true,
            };

            using Process? process = Process.Start(startInfo);
            _logger.LogInformation("Opened a launcher target of kind {Kind}.", kind);
            return OperationResult.Ok();
        }
        catch (Win32Exception ex)
        {
            _logger.LogWarning(ex, "Windows could not open the target.");
            return OperationResult.Fail($"Windows could not open the target: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "The target could not be started.");
            return OperationResult.Fail($"The target could not be started: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public OperationResult<bool> RevealInExplorer(string path)
    {
        OperationResult<bool> validation = PathSafety.ValidateFilePath(path, requireExists: true);
        if (!validation.IsSuccess)
        {
            return validation;
        }

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = "explorer.exe",
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add("/select,");
            startInfo.ArgumentList.Add(path);

            using Process? process = Process.Start(startInfo);
            return OperationResult.Ok();
        }
        catch (Win32Exception ex)
        {
            return OperationResult.Fail($"Explorer could not be opened: {ex.Message}");
        }
    }

    private bool _disposed;

    /// <summary>Kept for symmetry with other services; this type holds no unmanaged state.</summary>
    public void Dispose() => _disposed = true;
}

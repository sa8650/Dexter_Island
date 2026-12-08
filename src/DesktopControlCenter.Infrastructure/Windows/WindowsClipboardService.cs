using System.Runtime.InteropServices;
using System.Windows;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Clipboard access built on the WPF clipboard API with a Win32 retry loop,
/// because the clipboard is a shared resource that can be briefly locked by
/// another process.
/// </summary>
/// <remarks>
/// Monitoring uses <c>AddClipboardFormatListener</c> on a message-only window.
/// Only text is ever read; no other clipboard format is inspected.
/// </remarks>
public sealed class WindowsClipboardService : IClipboardService
{
    private const int MaxReadAttempts = 5;
    private const int RetryDelayMs = 40;

    private readonly ILogger<WindowsClipboardService> _logger;
    private ClipboardNotificationWindow? _listener;
    private bool _disposed;

    /// <summary>Creates the service.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsClipboardService(ILogger<WindowsClipboardService> logger) =>
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public event EventHandler<string>? TextChanged;

    /// <inheritdoc />
    public string? GetText()
    {
        if (!OperatingSystem.IsWindows() || !System.Windows.Clipboard.ContainsText())
        {
            return null;
        }

        for (int attempt = 0; attempt < MaxReadAttempts; attempt++)
        {
            try
            {
                return System.Windows.Clipboard.GetText();
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        _logger.LogDebug("Clipboard text could not be read because another process held the clipboard.");
        return null;
    }

    /// <inheritdoc />
    public OperationResult<bool> SetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!OperatingSystem.IsWindows())
        {
            return OperationResult.Fail("The clipboard is only available on Windows.");
        }

        for (int attempt = 0; attempt < MaxReadAttempts; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text);
                return OperationResult.Ok();
            }
            catch (COMException)
            {
                Thread.Sleep(RetryDelayMs);
            }
            catch (ExternalException)
            {
                Thread.Sleep(RetryDelayMs);
            }
        }

        return OperationResult.Fail("The clipboard is busy. Try again in a moment.");
    }

    /// <inheritdoc />
    public void StartMonitoring()
    {
        if (_disposed || _listener is not null)
        {
            return;
        }

        _listener = new ClipboardNotificationWindow();
        _listener.ClipboardChanged += OnClipboardChanged;
        _listener.Start();
    }

    /// <inheritdoc />
    public void StopMonitoring()
    {
        if (_listener is null)
        {
            return;
        }

        _listener.ClipboardChanged -= OnClipboardChanged;
        _listener.Dispose();
        _listener = null;
    }

    private void OnClipboardChanged(object? sender, EventArgs e)
    {
        string? text = GetText();
        if (!string.IsNullOrEmpty(text))
        {
            TextChanged?.Invoke(this, text);
        }
    }

    /// <summary>Stops monitoring and releases native resources.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopMonitoring();
    }
}

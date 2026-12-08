using System.ComponentModel;
using System.Runtime.InteropServices;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Registers up to one system-wide shortcut through <c>RegisterHotKey</c>.
/// </summary>
/// <remarks>
/// A dedicated message-only window receives <c>WM_HOTKEY</c>; no keyboard hook
/// is installed, so the application cannot observe anything except the exact
/// combination the user configured.
/// </remarks>
public sealed class GlobalHotkeyService : IHotkeyService
{
    private const int HotkeyId = 0x0B10;
    private const int WmHotkey = 0x0312;

    private readonly ILogger<GlobalHotkeyService> _logger;
    private readonly HotkeyMessageWindow _window;
    private bool _registered;
    private bool _disposed;

    /// <summary>Creates the service and its message window.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public GlobalHotkeyService(ILogger<GlobalHotkeyService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _window = new HotkeyMessageWindow();
        _window.HotkeyMessage += OnHotkeyMessage;
    }

    /// <inheritdoc />
    public event EventHandler? HotkeyPressed;

    /// <inheritdoc />
    public bool IsRegistered => _registered;

    /// <inheritdoc />
    public OperationResult<bool> Register(string shortcut)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Unregister();

        OperationResult<HotkeyGesture> parsed = HotkeyGesture.Parse(shortcut);
        if (!parsed.IsSuccess)
        {
            return OperationResult.Fail(parsed.Error ?? "The shortcut could not be parsed.");
        }

        HotkeyGesture gesture = parsed.Value!;
        uint modifiers = (uint)gesture.Modifiers | (uint)HotkeyModifiers.NoRepeat;

        if (!_window.TryRegister(HotkeyId, modifiers, gesture.VirtualKey))
        {
            int error = Marshal.GetLastWin32Error();
            string reason = error == 1409
                ? $"'{gesture}' is already used by another application."
                : $"Windows rejected '{gesture}' ({new Win32Exception(error).Message}).";

            _logger.LogWarning("Hotkey registration failed: {Reason}", reason);
            return OperationResult.Fail(reason);
        }

        _registered = true;
        _logger.LogInformation("Registered global shortcut {Shortcut}.", gesture.ToString());
        return OperationResult.Ok();
    }

    /// <inheritdoc />
    public void Unregister()
    {
        if (!_registered)
        {
            return;
        }

        _window.TryUnregister(HotkeyId);
        _registered = false;
    }

    private void OnHotkeyMessage(object? sender, EventArgs e) => HotkeyPressed?.Invoke(this, EventArgs.Empty);

    /// <summary>Unregisters and destroys the message window.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unregister();
        _window.HotkeyMessage -= OnHotkeyMessage;
        _window.Dispose();
    }
}

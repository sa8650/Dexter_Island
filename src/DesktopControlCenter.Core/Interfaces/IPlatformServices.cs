using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using ThemeMode = DesktopControlCenter.Core.Models.ThemeMode;

namespace DesktopControlCenter.Core.Interfaces;

/// <summary>Window positioning helpers that isolate Windows interop from the view models.</summary>
public interface IWindowPlacementService
{
    /// <summary>Returns the number of available screens.</summary>
    int ScreenCount { get; }

    /// <summary>Computes a top-left position for a panel of the given size.</summary>
    /// <param name="width">Panel width in device-independent pixels.</param>
    /// <param name="height">Panel height in device-independent pixels.</param>
    /// <param name="anchor">Requested docking edge.</param>
    /// <param name="monitorIndex">Zero-based screen index; clamped when out of range.</param>
    /// <param name="edgeMargin">Distance from the screen edge.</param>
    /// <returns>The work-area aware position.</returns>
    (double Left, double Top) GetPosition(double width, double height, PanelAnchor anchor, int monitorIndex, double edgeMargin);

    /// <summary>Resolves a manual drag position, or null when off-screen.</summary>
    /// <param name="left">Proposed left coordinate.</param>
    /// <param name="top">Proposed top coordinate.</param>
    /// <param name="width">Panel width.</param>
    /// <param name="height">Panel height.</param>
    (double Left, double Top)? ClampToVisibleScreen(double left, double top, double width, double height);
}

/// <summary>Single-instance enforcement via a named synchronisation primitive.</summary>
public interface ISingleInstanceGuard : IDisposable
{
    /// <summary>True when this process is the first instance.</summary>
    bool IsFirstInstance { get; }

    /// <summary>Raised when another instance tries to start.</summary>
    event EventHandler? SecondInstanceAttempted;

    /// <summary>Begins listening for other instances.</summary>
    void StartListening();

    /// <summary>Signals the running first instance that a second copy was started.</summary>
    void SignalExistingInstance();
}

/// <summary>Manages the per-user Windows "run at sign-in" registration.</summary>
public interface IStartupService
{
    /// <summary>True when the application is registered to start with Windows.</summary>
    bool IsEnabled { get; }

    /// <summary>Whether the underlying mechanism can be used at all.</summary>
    bool IsSupported { get; }

    /// <summary>Registers or removes automatic startup.</summary>
    /// <param name="enabled">Desired state.</param>
    /// <returns>Success or a human readable failure reason.</returns>
    OperationResult<bool> SetEnabled(bool enabled);
}

/// <summary>Registers a system-wide keyboard shortcut.</summary>
public interface IHotkeyService : IDisposable
{
    /// <summary>Raised on the UI thread when the registered shortcut fires.</summary>
    event EventHandler? HotkeyPressed;

    /// <summary>Binds a shortcut description such as <c>Ctrl+Shift+Space</c>.</summary>
    /// <param name="shortcut">Human readable shortcut.</param>
    /// <returns>Success, or a failure describing why the combination is unusable.</returns>
    OperationResult<bool> Register(string shortcut);

    /// <summary>Releases the current registration.</summary>
    void Unregister();

    /// <summary>True when a shortcut is currently registered.</summary>
    bool IsRegistered { get; }
}

/// <summary>Reads and writes the Windows clipboard, and reports change notifications.</summary>
public interface IClipboardService : IDisposable
{
    /// <summary>Reads the current clipboard text, or null when unavailable.</summary>
    string? GetText();

    /// <summary>Places text on the clipboard.</summary>
    /// <param name="text">Text to copy.</param>
    /// <returns>Success or a failure reason.</returns>
    OperationResult<bool> SetText(string text);

    /// <summary>Starts listening for clipboard changes.</summary>
    void StartMonitoring();

    /// <summary>Stops listening for clipboard changes.</summary>
    void StopMonitoring();

    /// <summary>Raised when the clipboard text changes while monitoring.</summary>
    event EventHandler<string>? TextChanged;
}

/// <summary>
/// Launches files, folders and programs through the Windows shell. Every target
/// is validated by this service before the shell is involved.
/// </summary>
public interface IProcessLauncher
{
    /// <summary>Launches a stored <see cref="LauncherItem"/>.</summary>
    /// <param name="item">Item to launch.</param>
    /// <returns>Success or a failure reason.</returns>
    OperationResult<bool> Launch(LauncherItem item);

    /// <summary>Opens a path or URL after validation.</summary>
    /// <param name="target">Path or URL.</param>
    /// <param name="kind">Declared kind of target.</param>
    /// <returns>Success or a failure reason.</returns>
    OperationResult<bool> Open(string target, LauncherItemKind kind);

    /// <summary>Reveals a file or folder in Explorer.</summary>
    /// <param name="path">Path to reveal.</param>
    OperationResult<bool> RevealInExplorer(string path);
}

/// <summary>Shows a local notification while the application is running.</summary>
public interface INotificationService
{
    /// <summary>Shows a short, non-blocking notification.</summary>
    /// <param name="title">Bold title line.</param>
    /// <param name="message">Body text.</param>
    /// <param name="isWarning">Use a warning presentation instead of an informational one.</param>
    void Notify(string title, string message, bool isWarning = false);

    /// <summary>True when the platform can present notifications at all.</summary>
    bool IsSupported { get; }
}

/// <summary>Detects the Windows app theme so the panel can follow it.</summary>
public interface IThemeWatcher : IDisposable
{
    /// <summary>Current effective theme.</summary>
    ThemeMode Current { get; }

    /// <summary>Raised when the Windows app theme changes.</summary>
    event EventHandler<ThemeMode>? ThemeChanged;

    /// <summary>Begins watching for theme changes.</summary>
    void Start();
}

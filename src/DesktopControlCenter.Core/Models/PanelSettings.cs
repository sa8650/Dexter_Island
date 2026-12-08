namespace DesktopControlCenter.Core.Models;

/// <summary>Where the floating panel is docked on the target monitor.</summary>
public enum PanelAnchor
{
    /// <summary>Top edge of the work area, horizontally centred (default).</summary>
    TopCenter = 0,

    /// <summary>Top edge of the work area, aligned to the left.</summary>
    TopLeft = 1,

    /// <summary>Top edge of the work area, aligned to the right.</summary>
    TopRight = 2,

    /// <summary>Bottom edge of the work area, horizontally centred.</summary>
    BottomCenter = 3,

    /// <summary>Position restored from the last manual drag, validated on load.</summary>
    Custom = 4,
}

/// <summary>Light/dark appearance selection.</summary>
public enum ThemeMode
{
    /// <summary>Follow the Windows apps theme setting.</summary>
    System = 0,

    /// <summary>Always use the light theme.</summary>
    Light = 1,

    /// <summary>Always use the dark theme.</summary>
    Dark = 2,
}

/// <summary>User-visible options for the floating pill and its panel.</summary>
public sealed class PanelSettings
{
    /// <summary>Selected theme.</summary>
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>Docking location of the collapsed pill.</summary>
    public PanelAnchor Anchor { get; set; } = PanelAnchor.TopCenter;

    /// <summary>Screen index used for placement. Clamped to the available screens.</summary>
    public int MonitorIndex { get; set; }

    /// <summary>Manual X coordinate used when <see cref="Anchor"/> is <see cref="PanelAnchor.Custom"/>.</summary>
    public double? CustomX { get; set; }

    /// <summary>Manual Y coordinate used when <see cref="Anchor"/> is <see cref="PanelAnchor.Custom"/>.</summary>
    public double? CustomY { get; set; }

    /// <summary>Horizontal distance in device-independent pixels from the screen edge.</summary>
    public double EdgeMargin { get; set; } = 8;

    /// <summary>Global shortcut that toggles the panel, stored in a normalised form.</summary>
    public string GlobalHotkey { get; set; } = "Ctrl+Shift+Space";

    /// <summary>Shortcut that opens the launcher directly.</summary>
    public string LauncherHotkey { get; set; } = "Ctrl+Shift+L";

    /// <summary>Start the application automatically when the user signs in.</summary>
    public bool LaunchAtStartup { get; set; }

    /// <summary>Show the pill on top of fullscreen applications. Off by default.</summary>
    public bool AlwaysOnTop { get; set; } = true;

    /// <summary>Number of milliseconds used for the expand/collapse animation.</summary>
    public int AnimationDurationMs { get; set; } = 220;

    /// <summary>Reduce motion; disables non-essential animation.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Width of the expanded panel in device-independent pixels.</summary>
    public double PanelWidth { get; set; } = 560;

    /// <summary>Height of the expanded panel in device-independent pixels.</summary>
    public double PanelHeight { get; set; } = 620;

    /// <summary>Scale factor applied to the whole user interface.</summary>
    public double UiScale { get; set; } = 1.0;
}

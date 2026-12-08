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

/// <summary>
/// The Windows light/dark axis.
/// </summary>
/// <remarks>
/// This is no longer stored as a user preference — <see cref="ThemePreset"/> owns
/// appearance — but it is still the value the platform reports for the operating
/// system's own theme, and it is still the shape of a version 1 settings file.
/// It therefore remains a live type rather than a migration-only relic: the theme
/// watcher, its interface and the "follow Windows" preset all depend on it.
/// </remarks>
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
    /// <summary>
    /// Selected appearance preset.
    /// </summary>
    /// <remarks>
    /// Persisted as a string so that a v1 file containing the old numeric theme
    /// cannot be mistaken for a preset value. <c>SettingsMigration</c>
    /// rewrites the old form before this property is bound.
    /// </remarks>
    /// <summary>
    /// Appearance preset. Defaults to <see cref="ThemePreset.PureBlack"/>, the
    /// product's resting identity; "follow Windows" remains available as an
    /// explicit choice rather than an implicit first-run state.
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ThemePreset>))]
    public ThemePreset Theme { get; set; } = ThemePreset.PureBlack;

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

    /// <summary>
    /// Width of the expanded panel in device-independent pixels. Clamped by
    /// <see cref="PanelLayout"/> into the supported responsive range.
    /// </summary>
    public double PanelWidth { get; set; } = PanelLayout.DefaultPanelWidth;

    /// <summary>Height of the expanded panel in device-independent pixels.</summary>
    public double PanelHeight { get; set; } = PanelLayout.DefaultPanelHeight;

    /// <summary>Which modules are visible and the order they appear in.</summary>
    public ModulePreferences Modules { get; set; } = new();

    /// <summary>Scale factor applied to the whole user interface.</summary>
    public double UiScale { get; set; } = 1.0;
}

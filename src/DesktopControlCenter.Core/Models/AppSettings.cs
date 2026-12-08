using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopControlCenter.Core.Models;

/// <summary>
/// Root user settings object. Every user-tunable option is represented here so
/// that it can be persisted to <c>settings/settings.json</c> and restored.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Schema version of the persisted settings document.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>General appearance and positioning options for the floating panel.</summary>
    public PanelSettings Panel { get; set; } = new();

    /// <summary>Monitoring refresh and history options.</summary>
    public MonitorSettings Monitor { get; set; } = new();

    /// <summary>Clipboard history options.</summary>
    public ClipboardSettings Clipboard { get; set; } = new();

    /// <summary>Pomodoro timer durations and options.</summary>
    public PomodoroSettings Pomodoro { get; set; } = new();

    /// <summary>Application launcher options.</summary>
    public LauncherSettings Launcher { get; set; } = new();

    /// <summary>Searchable plain-text serialization options.</summary>
    internal static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}

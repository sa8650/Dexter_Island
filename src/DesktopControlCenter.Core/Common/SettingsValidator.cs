using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Clamps every user-controlled settings value into a range the application can
/// actually honour. This is the single place where settings ranges live, so the
/// UI, the persistence layer and the tests cannot drift apart.
/// </summary>
public static class SettingsValidator
{
    /// <summary>Minimum hardware sample interval.</summary>
    public const int MinSampleIntervalMs = 1_000;

    /// <summary>Maximum hardware sample interval.</summary>
    public const int MaxSampleIntervalMs = 60_000;

    /// <summary>Minimum clipboard retention limit.</summary>
    public const int MinClipboardRetention = 5;

    /// <summary>Maximum clipboard retention limit.</summary>
    public const int MaxClipboardRetention = 2_000;

    /// <summary>Normalises <paramref name="settings"/> in place and returns it.</summary>
    /// <param name="settings">Settings object to clamp; null yields a default instance.</param>
    public static AppSettings Normalize(AppSettings? settings)
    {
        settings ??= new AppSettings();

        // The document is migrated before binding, so the version is already current.
        settings.SchemaVersion = Math.Max(SettingsMigration.CurrentVersion, settings.SchemaVersion);

        settings.Panel ??= new PanelSettings();
        settings.Monitor ??= new MonitorSettings();
        settings.Clipboard ??= new ClipboardSettings();
        settings.Pomodoro ??= new PomodoroSettings();
        settings.Launcher ??= new LauncherSettings();

        NormalizePanel(settings.Panel);
        NormalizeMonitor(settings.Monitor);
        NormalizeClipboard(settings.Clipboard);
        NormalizePomodoro(settings.Pomodoro);
        NormalizeLauncher(settings.Launcher);

        return settings;
    }

    private static void NormalizePanel(PanelSettings panel)
    {
        // An undefined value can only come from a corrupted or hand-edited file;
        // fall back to the shipped default rather than to "follow Windows".
        if (!Enum.IsDefined(panel.Theme))
        {
            panel.Theme = ThemePreset.PureBlack;
        }

        panel.Modules ??= new ModulePreferences();

        if (!Enum.IsDefined(panel.Anchor))
        {
            panel.Anchor = PanelAnchor.TopCenter;
        }

        panel.MonitorIndex = Math.Max(0, panel.MonitorIndex);
        panel.EdgeMargin = Math.Clamp(panel.EdgeMargin, 0, 400);
        panel.AnimationDurationMs = Math.Clamp(panel.AnimationDurationMs, 0, 1_500);
        panel.PanelWidth = Math.Clamp(panel.PanelWidth, PanelLayout.MinPanelWidth, PanelLayout.MaxPanelWidth);
        panel.PanelHeight = Math.Clamp(panel.PanelHeight, PanelLayout.MinPanelHeight, PanelLayout.MaxPanelHeight);
        panel.UiScale = Math.Clamp(panel.UiScale, 0.8, 2.0);
        panel.GlobalHotkey = NormalizeHotkey(panel.GlobalHotkey, "Ctrl+Shift+Space");
        panel.LauncherHotkey = NormalizeHotkey(panel.LauncherHotkey, "Ctrl+Shift+L");

        if (panel.Anchor == PanelAnchor.Custom && (panel.CustomX is null || panel.CustomY is null))
        {
            panel.Anchor = PanelAnchor.TopCenter;
        }
    }

    private static void NormalizeMonitor(MonitorSettings monitor)
    {
        monitor.SampleIntervalMs = Math.Clamp(monitor.SampleIntervalMs, MinSampleIntervalMs, MaxSampleIntervalMs);
        monitor.HistoryLength = Math.Clamp(monitor.HistoryLength, 10, 240);
    }

    private static void NormalizeClipboard(ClipboardSettings clipboard)
    {
        clipboard.RetentionLimit = Math.Clamp(clipboard.RetentionLimit, MinClipboardRetention, MaxClipboardRetention);
        clipboard.MaxEntryLength = Math.Clamp(clipboard.MaxEntryLength, 100, 500_000);
    }

    private static void NormalizePomodoro(PomodoroSettings pomodoro)
    {
        pomodoro.FocusMinutes = Math.Clamp(pomodoro.FocusMinutes, 1, 180);
        pomodoro.ShortBreakMinutes = Math.Clamp(pomodoro.ShortBreakMinutes, 1, 60);
        pomodoro.LongBreakMinutes = Math.Clamp(pomodoro.LongBreakMinutes, 1, 120);
        pomodoro.SessionsBeforeLongBreak = Math.Clamp(pomodoro.SessionsBeforeLongBreak, 1, 12);
    }

    private static void NormalizeLauncher(LauncherSettings launcher)
    {
        launcher.MaxResults = Math.Clamp(launcher.MaxResults, 5, 200);
        launcher.IndexRefreshMinutes = Math.Clamp(launcher.IndexRefreshMinutes, 0, 1_440);
        launcher.RecentLimit = Math.Clamp(launcher.RecentLimit, 0, 100);
    }

    private static string NormalizeHotkey(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}

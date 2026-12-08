namespace DesktopControlCenter.Core.Models;

/// <summary>Persisted position and duration snapshot used by the Pomodoro view.</summary>
public sealed class PomodoroSnapshot
{
    /// <summary>Phase that was active.</summary>
    public string Phase { get; set; } = "Focus";

    /// <summary>Remaining seconds when the snapshot was taken.</summary>
    public int RemainingSeconds { get; set; }

    /// <summary>Completed focus sessions in the current cycle.</summary>
    public int CompletedSessions { get; set; }

    /// <summary>UTC timestamp of the snapshot.</summary>
    public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A stored custom launcher shortcut.</summary>
public sealed class CustomShortcut
{
    /// <summary>Database identity.</summary>
    public long Id { get; set; }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Path or URL.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>Kind of target.</summary>
    public LauncherItemKind Kind { get; set; }

    /// <summary>Optional argument string. Only used for trusted, user-entered entries.</summary>
    public string? Arguments { get; set; }
}

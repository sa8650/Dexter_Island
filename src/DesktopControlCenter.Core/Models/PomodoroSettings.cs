namespace DesktopControlCenter.Core.Models;

/// <summary>Pomodoro durations, measured in minutes.</summary>
public sealed class PomodoroSettings
{
    /// <summary>Focus phase length.</summary>
    public int FocusMinutes { get; set; } = 25;

    /// <summary>Short break length.</summary>
    public int ShortBreakMinutes { get; set; } = 5;

    /// <summary>Long break length.</summary>
    public int LongBreakMinutes { get; set; } = 15;

    /// <summary>Completed focus sessions required before a long break.</summary>
    public int SessionsBeforeLongBreak { get; set; } = 4;

    /// <summary>Play a local Windows notification when a phase completes.</summary>
    public bool NotifyOnPhaseComplete { get; set; } = true;

    /// <summary>Automatically begin the next phase.</summary>
    public bool AutoStartNextPhase { get; set; }
}

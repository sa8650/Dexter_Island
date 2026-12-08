using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Productivity.Timer;

/// <summary>Phase the Pomodoro cycle is currently in.</summary>
public enum PomodoroPhase
{
    /// <summary>Work phase.</summary>
    Focus = 0,

    /// <summary>Short break.</summary>
    ShortBreak = 1,

    /// <summary>Long break after a full set of sessions.</summary>
    LongBreak = 2,
}

/// <summary>
/// Pure Pomodoro state machine: phases, durations and session counting.
/// </summary>
/// <remarks>
/// This type holds no timer, no UI and no Windows dependency, so every
/// transition is deterministic and fully unit-tested. The view model drives it
/// from a <see cref="System.Timers.Timer"/>, and the repository persists it.
/// </remarks>
public sealed class PomodoroEngine
{
    private readonly PomodoroSettings _settings;

    /// <summary>Creates the engine.</summary>
    /// <param name="settings">Durations and cycle length.</param>
    public PomodoroEngine(PomodoroSettings settings) =>
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>Current phase.</summary>
    public PomodoroPhase Phase { get; private set; } = PomodoroPhase.Focus;

    /// <summary>True while the phase is counting down.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Remaining seconds in the current phase.</summary>
    public int RemainingSeconds { get; private set; } = -1;

    /// <summary>Completed focus sessions in the current cycle.</summary>
    public int CompletedSessions { get; private set; }

    /// <summary>Total focus sessions completed since the engine was created.</summary>
    public int TotalFocusSessions { get; private set; }

    /// <summary>Duration of the current phase in seconds.</summary>
    public int PhaseDurationSeconds => Phase switch
    {
        PomodoroPhase.Focus => _settings.FocusMinutes * 60,
        PomodoroPhase.ShortBreak => _settings.ShortBreakMinutes * 60,
        _ => _settings.LongBreakMinutes * 60,
    };

    /// <summary>Remaining time in the current phase.</summary>
    public TimeSpan Remaining =>
        TimeSpan.FromSeconds(Math.Max(0, RemainingSeconds < 0 ? PhaseDurationSeconds : RemainingSeconds));

    /// <summary>Fraction of the phase that has elapsed, 0..1.</summary>
    public double Progress =>
        PhaseDurationSeconds <= 0
            ? 0
            : Math.Clamp(1.0 - (Remaining.TotalSeconds / PhaseDurationSeconds), 0, 1);

    /// <summary>Raised when a phase finishes and the engine moves to the next one.</summary>
    public event EventHandler<PomodoroPhaseCompletedEventArgs>? PhaseCompleted;

    /// <summary>Starts a fresh cycle in the focus phase.</summary>
    public void Reset()
    {
        Phase = PomodoroPhase.Focus;
        IsRunning = false;
        RemainingSeconds = _settings.FocusMinutes * 60;
        CompletedSessions = 0;
    }

    /// <summary>Starts or resumes counting.</summary>
    public void Start()
    {
        if (RemainingSeconds <= 0)
        {
            RemainingSeconds = PhaseDurationSeconds;
        }

        IsRunning = true;
    }

    /// <summary>Pauses counting, preserving the remaining time.</summary>
    public void Pause() => IsRunning = false;

    /// <summary>
    /// Advances the clock by one second. Called once per second by the driver.
    /// </summary>
    /// <returns>The completed phase when the countdown reached zero, otherwise null.</returns>
    public PomodoroPhaseCompletedEventArgs? Tick()
    {
        if (!IsRunning)
        {
            return null;
        }

        if (RemainingSeconds < 0)
        {
            RemainingSeconds = PhaseDurationSeconds;
        }

        RemainingSeconds--;

        if (RemainingSeconds > 0)
        {
            return null;
        }

        return AdvancePhase();
    }

    /// <summary>
    /// Completes the current phase immediately and moves to the next one.
    /// </summary>
    /// <returns>The completed phase description, or null when the phase was already complete.</returns>
    public PomodoroPhaseCompletedEventArgs? CompletePhaseNow() =>
        IsRunning || RemainingSeconds > 0 ? AdvancePhase() : null;

    private PomodoroPhaseCompletedEventArgs AdvancePhase()
    {
        PomodoroPhase completed = Phase;

        if (completed == PomodoroPhase.Focus)
        {
            CompletedSessions++;
            TotalFocusSessions++;
        }

        PomodoroPhase next = DetermineNextPhase(completed, CompletedSessions);

        if (completed == PomodoroPhase.LongBreak)
        {
            CompletedSessions = 0;
        }

        Phase = next;
        RemainingSeconds = PhaseDurationSeconds;
        IsRunning = _settings.AutoStartNextPhase;

        PomodoroPhaseCompletedEventArgs args = new(completed, next, CompletedSessions, TotalFocusSessions);
        PhaseCompleted?.Invoke(this, args);
        return args;
    }

    private PomodoroPhase DetermineNextPhase(PomodoroPhase completed, int completedSessions) => completed switch
    {
        PomodoroPhase.Focus => completedSessions >= Math.Max(1, _settings.SessionsBeforeLongBreak)
            ? PomodoroPhase.LongBreak
            : PomodoroPhase.ShortBreak,
        PomodoroPhase.ShortBreak => PomodoroPhase.Focus,
        PomodoroPhase.LongBreak => PomodoroPhase.Focus,
        _ => PomodoroPhase.Focus,
    };

    /// <summary>Restores a persisted state.</summary>
    /// <param name="phase">Stored phase.</param>
    /// <param name="remainingSeconds">Stored remaining seconds.</param>
    /// <param name="completedSessions">Stored completed-session count.</param>
    public void Restore(PomodoroPhase phase, int remainingSeconds, int completedSessions)
    {
        Phase = phase;
        RemainingSeconds = Math.Clamp(remainingSeconds, 0, Math.Max(PhaseDurationSeconds, remainingSeconds));
        CompletedSessions = Math.Max(0, completedSessions);
        IsRunning = false;
    }
}

/// <summary>Describes a completed Pomodoro phase.</summary>
/// <param name="Completed">Phase that just finished.</param>
/// <param name="Next">Phase that began.</param>
/// <param name="CompletedSessions">Sessions completed in the current cycle.</param>
/// <param name="TotalSessions">Sessions completed since start.</param>
public sealed class PomodoroPhaseCompletedEventArgs(
    PomodoroPhase completed,
    PomodoroPhase next,
    int completedSessions,
    int totalSessions) : EventArgs
{
    /// <summary>Phase that just finished.</summary>
    public PomodoroPhase Completed { get; } = completed;

    /// <summary>Phase that began.</summary>
    public PomodoroPhase Next { get; } = next;

    /// <summary>Sessions completed in the current cycle.</summary>
    public int CompletedSessions { get; } = completedSessions;

    /// <summary>Sessions completed since the engine started.</summary>
    public int TotalSessions { get; } = totalSessions;
}

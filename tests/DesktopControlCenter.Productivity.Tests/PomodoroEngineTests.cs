using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Timer;
using Xunit;

namespace DesktopControlCenter.Productivity.Tests;

/// <summary>Deterministic state-machine coverage for the Pomodoro cycle.</summary>
public sealed class PomodoroEngineTests
{
    private static PomodoroSettings Settings(int focus = 25, int shortBreak = 5, int longBreak = 15, int beforeLong = 4) =>
        new()
        {
            FocusMinutes = focus,
            ShortBreakMinutes = shortBreak,
            LongBreakMinutes = longBreak,
            SessionsBeforeLongBreak = beforeLong,
            AutoStartNextPhase = false,
        };

    [Fact]
    public void NewEngine_StartsInFocusWithFullDuration()
    {
        PomodoroEngine engine = new(Settings());

        Assert.Equal(PomodoroPhase.Focus, engine.Phase);
        Assert.False(engine.IsRunning);
        Assert.Equal(TimeSpan.FromMinutes(25), engine.Remaining);
        Assert.Equal(0, engine.Progress, 3);
    }

    [Fact]
    public void Tick_DoesNothingWhilePaused()
    {
        PomodoroEngine engine = new(Settings(focus: 1));
        TimeSpan before = engine.Remaining;

        Assert.Null(engine.Tick());
        Assert.Equal(before, engine.Remaining);
    }

    [Fact]
    public void FocusCompletion_MovesToShortBreak()
    {
        PomodoroEngine engine = new(Settings(focus: 1, shortBreak: 1));
        engine.Start();

        PomodoroPhaseCompletedEventArgs? completed = null;
        for (int i = 0; i < 60; i++)
        {
            completed = engine.Tick();
        }

        Assert.NotNull(completed);
        Assert.Equal(PomodoroPhase.Focus, completed!.Completed);
        Assert.Equal(PomodoroPhase.ShortBreak, completed.Next);
        Assert.Equal(1, engine.CompletedSessions);
        Assert.Equal(PomodoroPhase.ShortBreak, engine.Phase);
        Assert.False(engine.IsRunning);
    }

    [Fact]
    public void AfterLongBreakThreshold_LongBreakIsUsed()
    {
        PomodoroEngine engine = new(Settings(focus: 1, shortBreak: 1, longBreak: 1, beforeLong: 2));
        engine.Start();

        // Session 1 -> short break
        for (int i = 0; i < 60; i++)
        {
            engine.Tick();
        }

        // Break ends, back to focus
        engine.Start();
        for (int i = 0; i < 60; i++)
        {
            engine.Tick();
        }

        // Session 2 -> long break
        engine.Start();
        PomodoroPhaseCompletedEventArgs? completed = null;
        for (int i = 0; i < 60; i++)
        {
            completed = engine.Tick();
        }

        Assert.NotNull(completed);
        Assert.Equal(PomodoroPhase.LongBreak, completed!.Next);
    }

    [Fact]
    public void LongBreakCompletion_ResetsCycleCounter()
    {
        PomodoroEngine engine = new(Settings(focus: 1, shortBreak: 1, longBreak: 1, beforeLong: 1));
        engine.Start();

        engine.CompletePhaseNow(); // completes focus
        Assert.Equal(PomodoroPhase.LongBreak, engine.Phase);

        engine.Start();
        PomodoroPhaseCompletedEventArgs? completed = null;
        for (int i = 0; i < 60; i++)
        {
            completed = engine.Tick();
        }

        Assert.NotNull(completed);
        Assert.Equal(PomodoroPhase.Focus, completed!.Next);
        Assert.Equal(0, engine.CompletedSessions);
        Assert.Equal(PomodoroPhase.Focus, engine.Phase);
    }

    [Fact]
    public void AutoStartNextPhase_KeepsRunning()
    {
        PomodoroSettings settings = Settings(focus: 1, shortBreak: 1);
        settings.AutoStartNextPhase = true;
        PomodoroEngine engine = new(settings);
        engine.Start();

        for (int i = 0; i < 60; i++)
        {
            engine.Tick();
        }

        Assert.True(engine.IsRunning);
        Assert.Equal(PomodoroPhase.ShortBreak, engine.Phase);
    }

    [Fact]
    public void Progress_IncreasesAsTimePasses()
    {
        PomodoroEngine engine = new(Settings(focus: 1));
        engine.Start();

        for (int i = 0; i < 30; i++)
        {
            engine.Tick();
        }

        Assert.Equal(0.5, engine.Progress, 2);
    }

    [Fact]
    public void Restore_AppliesStoredStateAndStaysPaused()
    {
        PomodoroEngine engine = new(Settings());

        engine.Restore(PomodoroPhase.ShortBreak, 42, 3);

        Assert.Equal(PomodoroPhase.ShortBreak, engine.Phase);
        Assert.Equal(42, (int)engine.Remaining.TotalSeconds);
        Assert.Equal(3, engine.CompletedSessions);
        Assert.False(engine.IsRunning);
    }

    [Fact]
    public void Reset_ReturnsToInitialFocus()
    {
        PomodoroEngine engine = new(Settings(focus: 1));
        engine.Start();
        for (int i = 0; i < 10; i++)
        {
            engine.Tick();
        }

        engine.Reset();

        Assert.Equal(PomodoroPhase.Focus, engine.Phase);
        Assert.Equal(TimeSpan.FromMinutes(1), engine.Remaining);
        Assert.Equal(0, engine.CompletedSessions);
        Assert.False(engine.IsRunning);
    }
}

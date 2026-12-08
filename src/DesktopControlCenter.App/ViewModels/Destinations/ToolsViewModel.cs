using System.IO;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Calculator;
using DesktopControlCenter.Productivity.Timer;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>Pomodoro timer and calculator, presented as two local tools.</summary>
public sealed partial class ToolsViewModel : ViewModels.ViewModelBase
{
    private readonly PomodoroService _pomodoro;
    private readonly ISettingsService _settings;
    private readonly CalculatorEngine _calculator = new();
    private System.Windows.Threading.DispatcherTimer? _uiTimer;

    /// <summary>Creates the tools view model.</summary>
    /// <param name="pomodoro">Pomodoro service.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ToolsViewModel(PomodoroService pomodoro, ISettingsService settings, ILogger<ToolsViewModel> logger)
        : base(logger)
    {
        _pomodoro = pomodoro ?? throw new ArgumentNullException(nameof(pomodoro));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _pomodoro.StateChanged += OnPomodoroStateChanged;
    }

    // ---------------------------------------------------------------- Pomodoro

    /// <summary>Formatted remaining time, for example <c>24:59</c>.</summary>
    public string RemainingText => FormatDuration(_pomodoro.Engine.Remaining);

    /// <summary>Current phase caption.</summary>
    public string PhaseText => _pomodoro.Engine.Phase switch
    {
        PomodoroPhase.Focus => "Focus",
        PomodoroPhase.ShortBreak => "Short break",
        _ => "Long break",
    };

    /// <summary>Phase progress 0..1.</summary>
    public double PhaseProgress => _pomodoro.Engine.Progress;

    /// <summary>Session counter caption.</summary>
    public string SessionText =>
        $"{_pomodoro.Engine.CompletedSessions} of {_settings.Current.Pomodoro.SessionsBeforeLongBreak} sessions";

    /// <summary>True while the countdown is running.</summary>
    public bool IsRunning => _pomodoro.Engine.IsRunning;

    /// <summary>Caption for the start/pause button.</summary>
    public string StartPauseText => IsRunning ? "Pause" : "Start";

    /// <summary>Configured focus length in minutes.</summary>
    public int FocusMinutes
    {
        get => _settings.Current.Pomodoro.FocusMinutes;
        set => UpdatePomodoroSettings(s => s.FocusMinutes = Math.Clamp(value, 1, 180));
    }

    /// <summary>Configured short break in minutes.</summary>
    public int ShortBreakMinutes
    {
        get => _settings.Current.Pomodoro.ShortBreakMinutes;
        set => UpdatePomodoroSettings(s => s.ShortBreakMinutes = Math.Clamp(value, 1, 60));
    }

    /// <summary>Configured long break in minutes.</summary>
    public int LongBreakMinutes
    {
        get => _settings.Current.Pomodoro.LongBreakMinutes;
        set => UpdatePomodoroSettings(s => s.LongBreakMinutes = Math.Clamp(value, 1, 120));
    }

    /// <summary>Whether a local notification is shown at phase boundaries.</summary>
    public bool NotifyOnPhaseComplete
    {
        get => _settings.Current.Pomodoro.NotifyOnPhaseComplete;
        set => UpdatePomodoroSettings(s => s.NotifyOnPhaseComplete = value, restartPhase: false);
    }

    /// <summary>True when notifications are only delivered while the app runs.</summary>
    public string NotificationLimitation =>
        "Reminders appear only while Desktop Control Center is running.";

    /// <summary>Starts or pauses the timer.</summary>
    [RelayCommand]
    private void ToggleTimer()
    {
        if (_pomodoro.Engine.IsRunning)
        {
            _pomodoro.Pause();
        }
        else
        {
            _pomodoro.Start();
        }

        RaisePomodoroProperties();
    }

    /// <summary>Resets the cycle.</summary>
    [RelayCommand]
    private void ResetTimer()
    {
        _pomodoro.Reset();
        RaisePomodoroProperties();
    }

    /// <summary>Skips to the next phase.</summary>
    [RelayCommand]
    private void SkipPhase()
    {
        _pomodoro.SkipPhase();
        RaisePomodoroProperties();
    }

    // -------------------------------------------------------------- Calculator

    /// <summary>Calculator display.</summary>
    public string CalculatorDisplay => _calculator.Display;

    /// <summary>Pending expression preview.</summary>
    public string CalculatorExpression => _calculator.Expression;

    /// <summary>True when the calculator is showing an error.</summary>
    public bool CalculatorHasError => _calculator.HasError;

    /// <summary>Digits command.</summary>
    /// <param name="digit">Digit character.</param>
    [RelayCommand]
    private void CalculatorDigit(string digit)
    {
        if (!string.IsNullOrEmpty(digit))
        {
            _calculator.AppendDigit(digit[0]);
            RaiseCalculatorProperties();
        }
    }

    /// <summary>Decimal point command.</summary>
    [RelayCommand]
    private void CalculatorDecimal()
    {
        _calculator.AppendDecimalPoint();
        RaiseCalculatorProperties();
    }

    /// <summary>Clear command.</summary>
    [RelayCommand]
    private void CalculatorClear()
    {
        _calculator.Clear();
        RaiseCalculatorProperties();
    }

    /// <summary>Backspace command.</summary>
    [RelayCommand]
    private void CalculatorBackspace()
    {
        _calculator.Backspace();
        RaiseCalculatorProperties();
    }

    /// <summary>Sign toggle command.</summary>
    [RelayCommand]
    private void CalculatorToggleSign()
    {
        _calculator.ToggleSign();
        RaiseCalculatorProperties();
    }

    /// <summary>Percent command.</summary>
    [RelayCommand]
    private void CalculatorPercent()
    {
        _calculator.Percent();
        RaiseCalculatorProperties();
    }

    /// <summary>Operator command.</summary>
    /// <param name="op">Operator name: add, subtract, multiply or divide.</param>
    [RelayCommand]
    private void CalculatorOperator(string op)
    {
        global::DesktopControlCenter.Productivity.Calculator.CalculatorOperator? parsed = op?.ToLowerInvariant() switch
        {
            "add" => global::DesktopControlCenter.Productivity.Calculator.CalculatorOperator.Add,
            "subtract" => global::DesktopControlCenter.Productivity.Calculator.CalculatorOperator.Subtract,
            "multiply" => global::DesktopControlCenter.Productivity.Calculator.CalculatorOperator.Multiply,
            "divide" => global::DesktopControlCenter.Productivity.Calculator.CalculatorOperator.Divide,
            _ => null,
        };

        if (parsed is null)
        {
            return;
        }

        CalculatorStatus status = _calculator.SetOperator(parsed.Value);
        if (status == CalculatorStatus.DivideByZero)
        {
            ErrorMessage = "Cannot divide by zero.";
        }

        RaiseCalculatorProperties();
    }

    /// <summary>Evaluate command.</summary>
    [RelayCommand]
    private void CalculatorEquals()
    {
        CalculatorStatus status = _calculator.Evaluate();
        if (status == CalculatorStatus.DivideByZero)
        {
            ErrorMessage = "Cannot divide by zero.";
        }
        else if (status == CalculatorStatus.Overflow)
        {
            ErrorMessage = "The result is too large.";
        }

        RaiseCalculatorProperties();
    }

    /// <inheritdoc />
    public override Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        _uiTimer ??= CreateUiTimer();
        _uiTimer.Start();
        RaisePomodoroProperties();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task DeactivateAsync()
    {
        _uiTimer?.Stop();
        return Task.CompletedTask;
    }

    /// <summary>Refreshes the displayed values after the timer ticks.</summary>
    public void Refresh()
    {
        RaisePomodoroProperties();
    }

    private System.Windows.Threading.DispatcherTimer CreateUiTimer()
    {
        System.Windows.Threading.DispatcherTimer timer = new()
        {
            Interval = TimeSpan.FromMilliseconds(250),
        };
        timer.Tick += (_, _) => RaisePomodoroProperties();
        return timer;
    }

    private void OnPomodoroStateChanged(object? sender, EventArgs e) => RaisePomodoroProperties();

    private void UpdatePomodoroSettings(Action<PomodoroSettings> change, bool restartPhase = true)
    {
        change(_settings.Current.Pomodoro);
        OnPropertyChanged(nameof(FocusMinutes));
        OnPropertyChanged(nameof(ShortBreakMinutes));
        OnPropertyChanged(nameof(LongBreakMinutes));
        OnPropertyChanged(nameof(NotifyOnPhaseComplete));

        if (restartPhase)
        {
            _pomodoro.ApplySettings();
        }

        _ = PersistAsync();
    }

    private async Task PersistAsync()
    {
        try
        {
            await _settings.SaveAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = "The timer settings could not be saved.";
            Logger.LogWarning(ex, "Timer settings could not be saved.");
        }
    }

    private void RaisePomodoroProperties()
    {
        OnPropertyChanged(nameof(RemainingText));
        OnPropertyChanged(nameof(PhaseText));
        OnPropertyChanged(nameof(PhaseProgress));
        OnPropertyChanged(nameof(SessionText));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(StartPauseText));
    }

    private void RaiseCalculatorProperties()
    {
        OnPropertyChanged(nameof(CalculatorDisplay));
        OnPropertyChanged(nameof(CalculatorExpression));
        OnPropertyChanged(nameof(CalculatorHasError));
    }

    private static string FormatDuration(TimeSpan remaining) =>
        remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Minutes:00}:{remaining.Seconds:00}";
}

using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Productivity.Timer;

/// <summary>
/// Drives a <see cref="PomodoroEngine"/> from a one-second timer, persists the
/// state and raises local notifications at phase boundaries.
/// </summary>
/// <remarks>
/// The timer only runs while a phase is counting, and it stops when the
/// application exits. Notifications are therefore only delivered while the
/// application is running, which the user interface states explicitly.
/// </remarks>
public sealed class PomodoroService : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IPomodoroRepository _repository;
    private readonly INotificationService _notifications;
    private readonly ILogger<PomodoroService> _logger;
    private readonly System.Timers.Timer _timer;
    private readonly object _gate = new();
    private PomodoroEngine? _engine;
    private bool _disposed;

    /// <summary>Creates the service.</summary>
    /// <param name="settings">Settings provider.</param>
    /// <param name="repository">Pomodoro persistence.</param>
    /// <param name="notifications">Local notification service.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public PomodoroService(
        ISettingsService settings,
        IPomodoroRepository repository,
        INotificationService notifications,
        ILogger<PomodoroService> logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _timer = new System.Timers.Timer(1000) { AutoReset = true };
        _timer.Elapsed += OnTimerElapsed;
    }

    /// <summary>Raised whenever the displayed state changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised when a phase completes.</summary>
    public event EventHandler<PomodoroPhaseCompletedEventArgs>? PhaseCompleted;

    /// <summary>The engine, created on first use.</summary>
    public PomodoroEngine Engine => _engine ??= CreateEngine();

    /// <summary>Loads persisted state and applies current settings.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _engine = CreateEngine();

        PomodoroSnapshot? snapshot = await _repository.GetAsync(cancellationToken).ConfigureAwait(false);
        if (snapshot is not null)
        {
            PomodoroPhase phase = Enum.TryParse(snapshot.Phase, out PomodoroPhase parsed)
                ? parsed
                : PomodoroPhase.Focus;

            _engine.Restore(phase, snapshot.RemainingSeconds, snapshot.CompletedSessions);
            _logger.LogInformation("Restored the Pomodoro state.");
        }

        RaiseStateChanged();
    }

    /// <summary>Rebuilds the engine after the user changed durations.</summary>
    public void ApplySettings()
    {
        lock (_gate)
        {
            bool wasRunning = _engine?.IsRunning ?? false;
            _engine = CreateEngine();
            if (wasRunning)
            {
                _engine.Start();
                _timer.Start();
            }
        }

        RaiseStateChanged();
    }

    /// <summary>Starts or resumes the current phase.</summary>
    public void Start()
    {
        lock (_gate)
        {
            Engine.Start();
            _timer.Start();
        }

        RaiseStateChanged();
    }

    /// <summary>Pauses the current phase.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            Engine.Pause();
            _timer.Stop();
        }

        RaiseStateChanged();
        _ = PersistAsync();
    }

    /// <summary>Resets the whole cycle.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _timer.Stop();
            Engine.Reset();
        }

        RaiseStateChanged();
        _ = PersistAsync();
    }

    /// <summary>Skips to the next phase.</summary>
    public void SkipPhase()
    {
        lock (_gate)
        {
            Engine.CompletePhaseNow();
        }

        RaiseStateChanged();
    }

    private void OnTimerElapsed(object? sender, System.Timers.ElapsedEventArgs e)
    {
        PomodoroPhaseCompletedEventArgs? completed;
        lock (_gate)
        {
            completed = Engine.Tick();
            if (completed is not null && !Engine.IsRunning)
            {
                _timer.Stop();
            }
        }

        if (completed is not null)
        {
            NotifyCompletion(completed);
            PhaseCompleted?.Invoke(this, completed);
            _ = PersistAsync();
        }

        RaiseStateChanged();
    }

    private void NotifyCompletion(PomodoroPhaseCompletedEventArgs args)
    {
        if (!_settings.Current.Pomodoro.NotifyOnPhaseComplete)
        {
            return;
        }

        string title = args.Completed == PomodoroPhase.Focus ? "Focus session complete" : "Break over";
        string message = args.Completed == PomodoroPhase.Focus
            ? $"Nice work. {DescribePhase(args.Next)} starts next."
            : "Ready for the next focus session?";

        _notifications.Notify(title, message);
    }

    private static string DescribePhase(PomodoroPhase phase) => phase switch
    {
        PomodoroPhase.ShortBreak => "A short break",
        PomodoroPhase.LongBreak => "A long break",
        _ => "Focus",
    };

    private async Task PersistAsync()
    {
        try
        {
            PomodoroEngine engine = Engine;
            await _repository.SaveAsync(new PomodoroSnapshot
            {
                Phase = engine.Phase.ToString(),
                RemainingSeconds = (int)engine.Remaining.TotalSeconds,
                CompletedSessions = engine.CompletedSessions,
                SavedAt = DateTimeOffset.UtcNow,
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            _logger.LogDebug(ex, "The Pomodoro state could not be persisted.");
        }
    }

    private PomodoroEngine CreateEngine()
    {
        PomodoroEngine engine = new(_settings.Current.Pomodoro);
        engine.PhaseCompleted += (_, args) => PhaseCompleted?.Invoke(this, args);
        return engine;
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Stops the timer and releases resources.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Elapsed -= OnTimerElapsed;
        _timer.Dispose();
    }
}

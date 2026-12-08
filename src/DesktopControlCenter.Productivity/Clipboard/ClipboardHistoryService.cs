using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Productivity.Clipboard;

/// <summary>
/// Owns clipboard capture, persistence and retrieval.
/// </summary>
/// <remarks>
/// <para>
/// Collection is opt-in. The service only starts listening when the user
/// enables it in settings, and stops immediately when they pause it.
/// </para>
/// <para>
/// Clipboard contents are never written to the log and never leave the machine.
/// </para>
/// </remarks>
public sealed class ClipboardHistoryService : IDisposable
{
    private readonly IClipboardRepository _repository;
    private readonly IClipboardService _clipboard;
    private readonly ISettingsService _settings;
    private readonly ILogger<ClipboardHistoryService> _logger;
    private readonly ClipboardCapturePolicy _policy = new();
    private readonly SemaphoreSlim _captureLock = new(1, 1);
    private bool _monitoring;
    private bool _disposed;

    /// <summary>Creates the service.</summary>
    /// <param name="repository">Clipboard persistence.</param>
    /// <param name="clipboard">Clipboard access.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ClipboardHistoryService(
        IClipboardRepository repository,
        IClipboardService clipboard,
        ISettingsService settings,
        ILogger<ClipboardHistoryService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Raised when the stored history changes.</summary>
    public event EventHandler? HistoryChanged;

    /// <summary>True while capture is active.</summary>
    public bool IsMonitoring => _monitoring;

    /// <summary>Starts or stops capture according to the stored setting.</summary>
    public void ApplySettings()
    {
        if (_settings.Current.Clipboard.Enabled)
        {
            StartMonitoring();
        }
        else
        {
            StopMonitoring();
        }
    }

    /// <summary>Begins listening for clipboard changes.</summary>
    public void StartMonitoring()
    {
        if (_monitoring || _disposed)
        {
            return;
        }

        _clipboard.TextChanged += OnClipboardTextChanged;
        _clipboard.StartMonitoring();
        _monitoring = true;
        _logger.LogInformation("Clipboard monitoring started.");
    }

    /// <summary>Stops listening for clipboard changes.</summary>
    public void StopMonitoring()
    {
        if (!_monitoring)
        {
            return;
        }

        _clipboard.TextChanged -= OnClipboardTextChanged;
        _clipboard.StopMonitoring();
        _monitoring = false;
        _policy.Reset();
        _logger.LogInformation("Clipboard monitoring stopped.");
    }

    /// <summary>Captures text directly. Used by monitoring and by tests.</summary>
    /// <param name="text">Text to capture.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<CaptureDecision> CaptureAsync(string? text, CancellationToken cancellationToken = default)
    {
        ClipboardSettings settings = _settings.Current.Clipboard;
        CaptureDecision decision = _policy.Evaluate(text, settings);

        if (decision != CaptureDecision.Store || text is null)
        {
            return decision;
        }

        await _captureLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string cleaned = TextSanitizer.StripControlCharacters(text);
            ClipboardEntry entry = new()
            {
                Content = TextSanitizer.TruncateForStorage(cleaned, settings.MaxEntryLength),
                ContentHash = ContentHasher.Sha256Hex(cleaned),
                CapturedAt = DateTimeOffset.UtcNow,
            };

            await _repository.AddAsync(entry, cancellationToken).ConfigureAwait(false);
            await _repository.TrimAsync(settings.RetentionLimit, cancellationToken).ConfigureAwait(false);

            HistoryChanged?.Invoke(this, EventArgs.Empty);
            return CaptureDecision.Store;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            _logger.LogError(ex, "A clipboard entry could not be stored.");
            return CaptureDecision.Unusable;
        }
        finally
        {
            _captureLock.Release();
        }
    }

    /// <summary>Loads the recent history.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<ClipboardEntry>> GetHistoryAsync(CancellationToken cancellationToken = default) =>
        _repository.GetRecentAsync(_settings.Current.Clipboard.RetentionLimit, cancellationToken);

    /// <summary>Searches the history.</summary>
    /// <param name="term">Search text.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<ClipboardEntry>> SearchAsync(string term, CancellationToken cancellationToken = default) =>
        _repository.SearchAsync(term, _settings.Current.Clipboard.RetentionLimit, cancellationToken);

    /// <summary>Deletes one entry.</summary>
    /// <param name="id">Entry identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        bool deleted = await _repository.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        if (deleted)
        {
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }

        return deleted;
    }

    /// <summary>Deletes the entire history.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        _policy.Reset();
        await _repository.ClearAllAsync(cancellationToken).ConfigureAwait(false);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Copies an entry back to the clipboard.</summary>
    /// <param name="entry">Entry to copy.</param>
    public OperationResult<bool> CopyToClipboard(ClipboardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        // Put the text on the clipboard before updating the duplicate guard, so
        // re-copying an older entry is not immediately recorded as a new capture.
        OperationResult<bool> result = _clipboard.SetText(entry.Content);
        if (result.IsSuccess)
        {
            _policy.Reset();
            return result;
        }

        _policy.Reset();
        return result;
    }

    private async void OnClipboardTextChanged(object? sender, string text)
    {
        try
        {
            await CaptureAsync(text).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ObjectDisposedException)
        {
            // Shutting down.
        }
    }

    /// <summary>Stops monitoring and releases resources.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopMonitoring();
        _captureLock.Dispose();
    }
}

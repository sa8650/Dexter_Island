using System.IO;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Clipboard;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>
/// Clipboard history with an explicit opt-in switch, pause/resume, search,
/// per-entry copy/delete and a full clear.
/// </summary>
public sealed partial class ClipboardViewModel : ViewModels.ViewModelBase
{
    private readonly ClipboardHistoryService _history;
    private readonly ISettingsService _settings;

    /// <summary>Creates the clipboard view model.</summary>
    /// <param name="history">Clipboard history service.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ClipboardViewModel(
        ClipboardHistoryService history,
        ISettingsService settings,
        ILogger<ClipboardViewModel> logger)
        : base(logger)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _history.HistoryChanged += (_, _) => _ = ReloadAsync();
    }

    /// <summary>Stored entries.</summary>
    public ObservableCollection<ClipboardEntry> Entries { get; } = [];

    /// <summary>Search text.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = ReloadAsync();
            }
        }
    }

    private string _searchText = string.Empty;

    /// <summary>
    /// Master switch for collection. Turning it on is the only way the
    /// application ever reads the clipboard.
    /// </summary>
    public bool IsCollectionEnabled
    {
        get => _settings.Current.Clipboard.Enabled;
        set
        {
            if (_settings.Current.Clipboard.Enabled == value)
            {
                return;
            }

            _settings.Current.Clipboard.Enabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CollectionStateText));

            _history.ApplySettings();
            _ = PersistAsync();
        }
    }

    /// <summary>Retention limit shown in the privacy card.</summary>
    public int RetentionLimit
    {
        get => _settings.Current.Clipboard.RetentionLimit;
        set
        {
            int clamped = Math.Clamp(value, SettingsValidator.MinClipboardRetention, SettingsValidator.MaxClipboardRetention);
            if (_settings.Current.Clipboard.RetentionLimit == clamped)
            {
                return;
            }

            _settings.Current.Clipboard.RetentionLimit = clamped;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Human readable collection state.</summary>
    public string CollectionStateText => IsCollectionEnabled
        ? "Capturing text you copy"
        : "Collection is off";

    /// <summary>True when the list is empty.</summary>
    public bool HasNoEntries => Entries.Count == 0;

    /// <summary>True when an empty list is caused by a search.</summary>
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Count of stored entries.</summary>
    public string EntryCountText => Entries.Count == 0
        ? "No entries"
        : $"{Entries.Count} of {RetentionLimit} entries";

    /// <summary>True while a destructive action awaits confirmation.</summary>
    public bool IsConfirmingClear
    {
        get => _isConfirmingClear;
        private set => SetProperty(ref _isConfirmingClear, value);
    }

    private bool _isConfirmingClear;

    /// <inheritdoc />
    public override Task ActivateAsync(CancellationToken cancellationToken = default) =>
        ReloadAsync(cancellationToken);

    /// <summary>Reloads the visible history.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    [RelayCommand]
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        await RunGuardedAsync(
            async ct =>
            {
                IReadOnlyList<ClipboardEntry> loaded = string.IsNullOrWhiteSpace(SearchText)
                    ? await _history.GetHistoryAsync(ct).ConfigureAwait(true)
                    : await _history.SearchAsync(SearchText, ct).ConfigureAwait(true);

                Entries.Clear();
                foreach (ClipboardEntry entry in loaded)
                {
                    Entries.Add(entry);
                }

                OnPropertyChanged(nameof(HasNoEntries));
                OnPropertyChanged(nameof(IsSearching));
                OnPropertyChanged(nameof(EntryCountText));
            },
            "Clipboard history could not be loaded.",
            cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Toggles the collection switch.</summary>
    [RelayCommand]
    private void ToggleCollection() => IsCollectionEnabled = !IsCollectionEnabled;

    /// <summary>Copies an entry back to the clipboard.</summary>
    /// <param name="entry">Entry to copy.</param>
    [RelayCommand]
    private void CopyEntry(ClipboardEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        OperationResult<bool> result = _history.CopyToClipboard(entry);
        StatusMessage = result.IsSuccess ? "Copied to clipboard" : result.Error;
    }

    /// <summary>Deletes one entry.</summary>
    /// <param name="entry">Entry to delete.</param>
    [RelayCommand]
    private async Task DeleteEntry(ClipboardEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                await _history.DeleteAsync(entry.Id, ct).ConfigureAwait(true);
                await ReloadAsync(ct).ConfigureAwait(true);
            },
            "The entry could not be deleted.").ConfigureAwait(true);
    }

    /// <summary>Asks for confirmation before clearing the whole history.</summary>
    [RelayCommand]
    private void RequestClearAll()
    {
        IsConfirmingClear = Entries.Count > 0;
    }

    /// <summary>Cancels a pending clear.</summary>
    [RelayCommand]
    private void CancelClear() => IsConfirmingClear = false;

    /// <summary>Clears the whole history after confirmation.</summary>
    [RelayCommand]
    private async Task ConfirmClearAll()
    {
        IsConfirmingClear = false;

        await RunGuardedAsync(
            async ct =>
            {
                await _history.ClearAllAsync(ct).ConfigureAwait(true);
                await ReloadAsync(ct).ConfigureAwait(true);
                StatusMessage = "Clipboard history cleared";
            },
            "The history could not be cleared.").ConfigureAwait(true);
    }

    private async Task PersistAsync()
    {
        try
        {
            OperationResult<bool> result = await _settings.SaveAsync().ConfigureAwait(true);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.Error;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = "The setting could not be saved. " + ex.Message;
        }
    }
}

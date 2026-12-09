using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Launcher.Services;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>One search result row in the launcher.</summary>
public sealed partial class LauncherRowViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    /// <summary>Creates a row.</summary>
    /// <param name="item">Item to present.</param>
    public LauncherRowViewModel(LauncherItem item)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
    }

    /// <summary>The underlying item.</summary>
    public LauncherItem Item { get; }

    /// <summary>Display name.</summary>
    public string Name => Item.Name;

    /// <summary>Kind description shown next to the name.</summary>
    public string KindLabel => Item.Kind switch
    {
        LauncherItemKind.Application => "Application",
        LauncherItemKind.Folder => "Folder",
        LauncherItemKind.File => "File",
        _ => "Website",
    };

    /// <summary>Glyph representing the kind.</summary>
    public string Glyph => Item.Kind switch
    {
        LauncherItemKind.Application => "\uE737",
        LauncherItemKind.Folder => "\uE8B7",
        LauncherItemKind.File => "\uE8A5",
        _ => "\uE774",
    };

    /// <summary>Target path or URL.</summary>
    public string Target => Item.Target;

    /// <summary>True when the item is a favourite.</summary>
    public bool IsFavorite => Item.IsFavorite;

    /// <summary>Raises change notifications after the favourite state changed.</summary>
    public void NotifyFavoriteChanged() => OnPropertyChanged(nameof(IsFavorite));
}

/// <summary>
/// Application launcher: search, keyboard navigation, favourites, recents and
/// custom shortcut management.
/// </summary>
public sealed partial class LauncherViewModel : ViewModels.ViewModelBase
{
    private readonly LauncherService _launcher;
    private readonly ILogger<LauncherViewModel> _launcherLogger;

    /// <summary>Creates the launcher view model.</summary>
    /// <param name="launcher">Launcher service.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public LauncherViewModel(LauncherService launcher, ILogger<LauncherViewModel> logger)
        : base(logger)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _launcherLogger = logger;
        _launcher.StateChanged += (_, _) => RefreshLists();
        _launcher.IndexUpdated += (_, _) => OnPropertyChanged(nameof(IndexSummary));
    }

    /// <summary>Raised when the view should move focus to the search box.</summary>
    public event EventHandler? FocusSearchRequested;

    /// <summary>Current search results.</summary>
    public ObservableCollection<LauncherRowViewModel> Results { get; } = [];

    /// <summary>Favourite items.</summary>
    public ObservableCollection<LauncherRowViewModel> Favorites { get; } = [];

    /// <summary>Recently launched items.</summary>
    public ObservableCollection<LauncherRowViewModel> Recents { get; } = [];

    /// <summary>User-defined shortcuts.</summary>
    public ObservableCollection<CustomShortcut> CustomShortcuts { get; } = [];

    /// <summary>Search text.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplySearch();
            }
        }
    }

    private string _searchText = string.Empty;

    /// <summary>Currently highlighted result.</summary>
    public LauncherRowViewModel? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (SetProperty(ref _selectedResult, value))
            {
                _ = value;
            }
        }
    }

    private LauncherRowViewModel? _selectedResult;

    /// <summary>Description of the index size, shown under the search box.</summary>
    public string IndexSummary => _launcher.IndexedItemCount == 0
        ? "Building the index…"
        : $"{_launcher.IndexedItemCount:N0} items indexed";

    /// <summary>True when a search produced no results.</summary>
    public bool HasNoResults => Results.Count == 0;

    /// <summary>New shortcut name being edited in the add form.</summary>
    public string NewShortcutName
    {
        get => _newShortcutName;
        set => SetProperty(ref _newShortcutName, value);
    }

    private string _newShortcutName = string.Empty;

    /// <summary>New shortcut target being edited in the add form.</summary>
    public string NewShortcutTarget
    {
        get => _newShortcutTarget;
        set => SetProperty(ref _newShortcutTarget, value);
    }

    private string _newShortcutTarget = string.Empty;

    /// <summary>Kind chosen for a new shortcut.</summary>
    public LauncherItemKind NewShortcutKind
    {
        get => _newShortcutKind;
        set => SetProperty(ref _newShortcutKind, value);
    }

    private LauncherItemKind _newShortcutKind = LauncherItemKind.Application;

    /// <summary>True while custom shortcuts are being edited.</summary>
    public bool IsEditingShortcuts
    {
        get => _isEditingShortcuts;
        set => SetProperty(ref _isEditingShortcuts, value);
    }

    private bool _isEditingShortcuts;

    /// <summary>Shows or hides the custom shortcut editor.</summary>
    [RelayCommand]
    private void ToggleShortcutEditor() => IsEditingShortcuts = !IsEditingShortcuts;

    /// <summary>Asks the view to focus the search box.</summary>
    public void RequestSearchFocus() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public override async Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        await RunGuardedAsync(
            async ct =>
            {
                await _launcher.InitializeAsync(ct).ConfigureAwait(true);
                RefreshLists();
                ApplySearch();
                FocusSearchRequested?.Invoke(this, EventArgs.Empty);
            },
            "The launcher could not be prepared.",
            cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Launches the highlighted result.</summary>
    [RelayCommand]
    private async Task LaunchSelected()
    {
        LauncherRowViewModel? row = SelectedResult ?? Results.FirstOrDefault();
        if (row is null)
        {
            return;
        }

        await LaunchItemAsync(row.Item).ConfigureAwait(true);
    }

    /// <summary>Launches a specific launcher item.</summary>
    /// <param name="item">Item to launch.</param>
    [RelayCommand]
    public async Task LaunchItemAsync(LauncherItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        OperationResult<bool> result = await _launcher.LaunchAsync(item).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error;
            return;
        }

        StatusMessage = $"Opened {item.Name}";
    }

    /// <summary>Moves the selection down one row.</summary>
    [RelayCommand]
    private void SelectNext()
    {
        if (Results.Count == 0)
        {
            return;
        }

        int index = SelectedResult is null ? 0 : Results.IndexOf(SelectedResult) + 1;
        SelectedResult = Results[Math.Clamp(index, 0, Results.Count - 1)];
    }

    /// <summary>Moves the selection up one row.</summary>
    [RelayCommand]
    private void SelectPrevious()
    {
        if (Results.Count == 0)
        {
            return;
        }

        int index = SelectedResult is null ? 0 : Results.IndexOf(SelectedResult) - 1;
        SelectedResult = Results[Math.Clamp(index, 0, Results.Count - 1)];
    }

    /// <summary>Toggles the favourite state of a row.</summary>
    /// <param name="row">Row to toggle.</param>
    [RelayCommand]
    private async Task ToggleFavorite(LauncherRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                await _launcher.SetFavoriteAsync(row.Item, !row.Item.IsFavorite, ct).ConfigureAwait(true);
                row.NotifyFavoriteChanged();
            },
            "The favourite could not be updated.").ConfigureAwait(true);
    }

    /// <summary>Adds the shortcut described by the add form.</summary>
    [RelayCommand]
    private async Task AddShortcut()
    {
        await RunGuardedAsync(
            async ct =>
            {
                OperationResult<LauncherItem> result = await _launcher.AddCustomShortcutAsync(
                    NewShortcutName,
                    NewShortcutTarget,
                    NewShortcutKind,
                    ct).ConfigureAwait(true);

                if (!result.IsSuccess)
                {
                    ErrorMessage = result.Error;
                    return;
                }

                NewShortcutName = string.Empty;
                NewShortcutTarget = string.Empty;
                StatusMessage = "Shortcut added";
                RefreshLists();
            },
            "The shortcut could not be added.").ConfigureAwait(true);
    }

    /// <summary>Deletes a custom shortcut.</summary>
    /// <param name="shortcut">Shortcut to delete.</param>
    [RelayCommand]
    private async Task DeleteShortcut(CustomShortcut? shortcut)
    {
        if (shortcut is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                await _launcher.DeleteCustomShortcutAsync(shortcut.Id, ct).ConfigureAwait(true);
                RefreshLists();
            },
            "The shortcut could not be deleted.").ConfigureAwait(true);
    }

    /// <summary>Rebuilds the index on demand.</summary>
    [RelayCommand]
    private async Task RefreshIndex()
    {
        await RunGuardedAsync(
            async ct =>
            {
                await _launcher.RefreshIndexAsync(ct).ConfigureAwait(true);
                OnPropertyChanged(nameof(IndexSummary));
                ApplySearch();
                StatusMessage = "Index refreshed";
            },
            "The index could not be rebuilt.").ConfigureAwait(true);
    }

    private void ApplySearch()
    {
        IReadOnlyList<LauncherItem> matches = _launcher.Search(SearchText);

        Results.Clear();
        foreach (LauncherItem item in matches)
        {
            Results.Add(new LauncherRowViewModel(item));
        }

        SelectedResult = Results.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoResults));
    }

    private void RefreshLists()
    {
        Favorites.Clear();
        foreach (LauncherItem item in _launcher.GetFavorites())
        {
            Favorites.Add(new LauncherRowViewModel(item));
        }

        Recents.Clear();
        foreach (LauncherItem item in _launcher.GetRecents())
        {
            Recents.Add(new LauncherRowViewModel(item));
        }

        CustomShortcuts.Clear();
        foreach (CustomShortcut shortcut in _launcher.GetCustomShortcuts())
        {
            CustomShortcuts.Add(shortcut);
        }

        _launcherLogger.LogDebug("Launcher lists refreshed.");
    }
}

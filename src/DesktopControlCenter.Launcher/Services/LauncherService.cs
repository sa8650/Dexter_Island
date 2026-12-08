using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Launcher.Services;

/// <summary>
/// Public entry point for the launcher: index management, search, favourites,
/// recent items and validated launching.
/// </summary>
public sealed class LauncherService
{
    private readonly ShortcutIndex _index;
    private readonly ILauncherRepository _repository;
    private readonly IProcessLauncher _launcher;
    private readonly ISettingsService _settings;
    private readonly ILogger<LauncherService> _logger;

    private readonly List<LauncherItem> _favorites = [];
    private readonly List<LauncherItem> _recents = [];
    private readonly List<CustomShortcut> _customShortcuts = [];
    private readonly object _gate = new();
    private bool _initialized;

    /// <summary>Creates the service.</summary>
    /// <param name="index">Shortcut index.</param>
    /// <param name="repository">Launcher persistence.</param>
    /// <param name="launcher">Validated process launcher.</param>
    /// <param name="settings">Settings provider.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public LauncherService(
        ShortcutIndex index,
        ILauncherRepository repository,
        IProcessLauncher launcher,
        ISettingsService settings,
        ILogger<LauncherService> logger)
    {
        _index = index ?? throw new ArgumentNullException(nameof(index));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Raised after favourites or recents change.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Raised when the shortcut index finishes rebuilding.</summary>
    public event EventHandler? IndexUpdated;

    /// <summary>Number of indexed items.</summary>
    public int IndexedItemCount => _index.Count;

    /// <summary>Loads favourites, recents and custom shortcuts, then builds the index.</summary>
    /// <param name="cancellationToken">Cancels initialisation.</param>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        _favorites.Clear();
        _favorites.AddRange(await _repository.GetFavoritesAsync(cancellationToken).ConfigureAwait(false));

        _recents.Clear();
        _recents.AddRange(await _repository
            .GetRecentAsync(_settings.Current.Launcher.RecentLimit, cancellationToken)
            .ConfigureAwait(false));

        _customShortcuts.Clear();
        _customShortcuts.AddRange(await _repository.GetCustomShortcutsAsync(cancellationToken).ConfigureAwait(false));

        foreach (CustomShortcut shortcut in _customShortcuts)
        {
            _index.AddCustomShortcut(shortcut);
        }

        _index.IndexRebuilt += (_, _) => IndexUpdated?.Invoke(this, EventArgs.Empty);
        await RefreshIndexAsync(cancellationToken).ConfigureAwait(false);

        _initialized = true;
    }

    /// <summary>Rebuilds the shortcut index.</summary>
    /// <param name="cancellationToken">Cancels the rebuild.</param>
    public async Task RefreshIndexAsync(CancellationToken cancellationToken = default)
    {
        await _index.RebuildAsync(_settings.Current.Launcher, cancellationToken).ConfigureAwait(false);

        // Custom shortcuts live outside the discovered set, so re-add them.
        foreach (CustomShortcut shortcut in _customShortcuts)
        {
            _index.AddCustomShortcut(shortcut);
        }

        IndexUpdated?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Searches the index. The query is matched in memory and never used to
    /// traverse the file system.
    /// </summary>
    /// <param name="query">User query.</param>
    public IReadOnlyList<LauncherItem> Search(string? query)
    {
        if (!PathSafety.IsSafeSearchQuery(query))
        {
            return [];
        }

        LauncherSettings settings = _settings.Current.Launcher;
        IReadOnlyList<LauncherItem> indexed = _index.Items;

        HashSet<string> favouriteIds;
        List<LauncherItem> recents;
        lock (_gate)
        {
            favouriteIds = _favorites.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
            recents = [.. _recents];
        }

        // Favourites and recents take part in ranking even if the index has not
        // discovered them (for example a file on the Desktop).
        Dictionary<string, LauncherItem> merged = new(StringComparer.Ordinal);
        foreach (LauncherItem item in indexed.Concat(_favorites).Concat(recents))
        {
            merged[item.Id] = item;
        }

        IReadOnlyList<LauncherItem> ranked = LauncherSearch.Rank(
            merged.Values, query, favouriteIds, settings.MaxResults);

        foreach (LauncherItem item in ranked)
        {
            item.IsFavorite = favouriteIds.Contains(item.Id);
        }

        return ranked;
    }

    /// <summary>Returns favourite items.</summary>
    public IReadOnlyList<LauncherItem> GetFavorites()
    {
        lock (_gate)
        {
            return _favorites.ToArray();
        }
    }

    /// <summary>Returns recently launched items.</summary>
    public IReadOnlyList<LauncherItem> GetRecents()
    {
        lock (_gate)
        {
            return _recents.ToArray();
        }
    }

    /// <summary>Adds or removes a favourite.</summary>
    /// <param name="item">Item to toggle.</param>
    /// <param name="isFavorite"></param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task SetFavoriteAsync(LauncherItem item, bool isFavorite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        await _repository.SetFavoriteAsync(item, isFavorite, cancellationToken).ConfigureAwait(false);
        item.IsFavorite = isFavorite;

        lock (_gate)
        {
            _favorites.RemoveAll(f => string.Equals(f.Id, item.Id, StringComparison.Ordinal));
            if (isFavorite)
            {
                _favorites.Add(item);
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Validates and launches an item, then records it in the recent list.
    /// </summary>
    /// <param name="item">Item to launch.</param>
    /// <param name="cancellationToken">Cancels the bookkeeping.</param>
    public async Task<OperationResult<bool>> LaunchAsync(LauncherItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        OperationResult<bool> result = _launcher.Launch(item);
        if (!result.IsSuccess)
        {
            _logger.LogWarning("A launch request was rejected: {Reason}", result.Error);
            return result;
        }

        try
        {
            await _repository.RecordLaunchAsync(item, cancellationToken).ConfigureAwait(false);

            lock (_gate)
            {
                _recents.RemoveAll(r => string.Equals(r.Id, item.Id, StringComparison.Ordinal));
                item.LastUsedAt = DateTimeOffset.UtcNow;
                item.UseCount++;
                _recents.Insert(0, item);

                int limit = Math.Max(0, _settings.Current.Launcher.RecentLimit);
                if (_recents.Count > limit)
                {
                    _recents.RemoveRange(limit, _recents.Count - limit);
                }
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            // Recording history is a convenience; a failure must not undo a
            // successful launch from the user's point of view.
            _logger.LogWarning(ex, "The launch could not be recorded in the recent list.");
        }

        return result;
    }

    /// <summary>Adds a custom shortcut after validating its target.</summary>
    /// <param name="name">Display name.</param>
    /// <param name="target">Path or URL.</param>
    /// <param name="kind">Kind of target.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<LauncherItem>> AddCustomShortcutAsync(
        string name,
        string target,
        LauncherItemKind kind,
        CancellationToken cancellationToken = default)
    {
        OperationResult<bool> validation = kind == LauncherItemKind.Website
            ? PathSafety.ValidateWebUrl(target)
            : PathSafety.ValidateFilePath(target);

        if (!validation.IsSuccess)
        {
            return OperationResult.Failure<LauncherItem>(validation.Error!);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure<LauncherItem>("A shortcut needs a name.");
        }

        CustomShortcut stored = await _repository.AddCustomShortcutAsync(new CustomShortcut
        {
            Name = name.Trim(),
            Target = target.Trim(),
            Kind = kind,
        }, cancellationToken).ConfigureAwait(false);

        lock (_gate)
        {
            _customShortcuts.Add(stored);
        }

        _index.AddCustomShortcut(stored);
        StateChanged?.Invoke(this, EventArgs.Empty);

        LauncherItem? item = ShortcutIndex.CreateCustomItem(stored);
        return item is null
            ? OperationResult.Failure<LauncherItem>("The shortcut could not be indexed.")
            : OperationResult.Success(item);
    }

    /// <summary>Loads the stored custom shortcuts.</summary>
    public IReadOnlyList<CustomShortcut> GetCustomShortcuts()
    {
        lock (_gate)
        {
            return _customShortcuts.ToArray();
        }
    }

    /// <summary>Deletes a custom shortcut.</summary>
    /// <param name="id">Shortcut identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<bool> DeleteCustomShortcutAsync(long id, CancellationToken cancellationToken = default)
    {
        CustomShortcut? shortcut;
        lock (_gate)
        {
            shortcut = _customShortcuts.FirstOrDefault(s => s.Id == id);
        }

        if (shortcut is null)
        {
            return false;
        }

        bool deleted = await _repository.DeleteCustomShortcutAsync(id, cancellationToken).ConfigureAwait(false);
        if (!deleted)
        {
            return false;
        }

        lock (_gate)
        {
            _customShortcuts.RemoveAll(s => s.Id == id);
        }

        _index.RemoveCustomShortcut(shortcut.Target);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
}

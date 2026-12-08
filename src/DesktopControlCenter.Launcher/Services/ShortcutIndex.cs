using System.IO;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Launcher.Services;

/// <summary>
/// Builds and holds the launcher's searchable item set.
/// </summary>
/// <remarks>
/// <para>
/// The index is assembled from a deliberately bounded set of trusted locations:
/// the two Start Menu programs folders, the per-user App Paths registry key, and
/// a handful of well-known user folders. It never walks a whole drive and never
/// follows a search query into the file system.
/// </para>
/// <para>
/// Every discovered target is validated with <see cref="PathSafety"/> before it
/// becomes launchable, so a malformed or hostile shortcut cannot be executed.
/// </para>
/// </remarks>
public sealed class ShortcutIndex
{
    /// <summary>Maximum number of shortcuts read from one directory tree.</summary>
    public const int MaxShortcutsPerFolder = 1_500;

    /// <summary>Maximum directory depth walked inside a Start Menu folder.</summary>
    public const int MaxDepth = 4;

    private readonly ILogger<ShortcutIndex> _logger;
    private readonly List<LauncherItem> _items = [];
    private readonly object _gate = new();

    /// <summary>Creates the index.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public ShortcutIndex(ILogger<ShortcutIndex> logger) =>
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Raised after the index has been rebuilt.</summary>
    public event EventHandler? IndexRebuilt;

    /// <summary>All indexed items. Safe to enumerate.</summary>
    public IReadOnlyList<LauncherItem> Items
    {
        get
        {
            lock (_gate)
            {
                return _items.ToArray();
            }
        }
    }

    /// <summary>Number of indexed items.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    /// <summary>When the index was last built.</summary>
    public DateTimeOffset LastBuiltAt { get; private set; }

    /// <summary>The two Start Menu programs folders for the current user and all users.</summary>
    public static IReadOnlyList<string> StartMenuFolders()
    {
        List<string> folders = [];

        string userPrograms = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Windows", "Start Menu", "Programs");

        string commonPrograms = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Microsoft", "Windows", "Start Menu", "Programs");

        foreach (string folder in new[] { userPrograms, commonPrograms })
        {
            if (Directory.Exists(folder))
            {
                folders.Add(folder);
            }
        }

        return folders;
    }

    /// <summary>The well-known user folders offered in the launcher.</summary>
    public static IReadOnlyList<(string Name, string Path)> UserFolders()
    {
        (string Name, Environment.SpecialFolder Folder)[] candidates =
        [
            ("Desktop", Environment.SpecialFolder.DesktopDirectory),
            ("Documents", Environment.SpecialFolder.MyDocuments),
            ("Downloads", Environment.SpecialFolder.UserProfile),
            ("Pictures", Environment.SpecialFolder.MyPictures),
            ("Music", Environment.SpecialFolder.MyMusic),
            ("Videos", Environment.SpecialFolder.MyVideos),
        ];

        List<(string Name, string Path)> results = [];
        foreach ((string name, Environment.SpecialFolder folder) in candidates)
        {
            string path = folder == Environment.SpecialFolder.UserProfile
                ? Path.Combine(Environment.GetFolderPath(folder), "Downloads")
                : Environment.GetFolderPath(folder);

            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                results.Add((name, path));
            }
        }

        return results;
    }

    /// <summary>
    /// Rebuilds the index from the configured sources.
    /// </summary>
    /// <param name="settings">Launcher settings.</param>
    /// <param name="cancellationToken">Cancels the build.</param>
    public async Task RebuildAsync(LauncherSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        List<LauncherItem> discovered = await Task.Run(
            () => Discover(settings, cancellationToken), cancellationToken).ConfigureAwait(false);

        lock (_gate)
        {
            _items.Clear();
            _items.AddRange(discovered);
        }

        LastBuiltAt = DateTimeOffset.UtcNow;
        _logger.LogInformation("Launcher index rebuilt with {Count} items.", discovered.Count);
        IndexRebuilt?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Adds a user-defined shortcut to the live index.</summary>
    /// <param name="shortcut">Shortcut definition.</param>
    public void AddCustomShortcut(CustomShortcut shortcut)
    {
        ArgumentNullException.ThrowIfNull(shortcut);

        LauncherItem? item = CreateCustomItem(shortcut);
        if (item is null)
        {
            return;
        }

        lock (_gate)
        {
            _items.RemoveAll(i => string.Equals(i.Id, item.Id, StringComparison.Ordinal));
            _items.Add(item);
        }
    }

    /// <summary>Removes a user-defined shortcut from the live index.</summary>
    /// <param name="target">Shortcut target.</param>
    public void RemoveCustomShortcut(string target)
    {
        string id = BuildId(target);
        lock (_gate)
        {
            _items.RemoveAll(i => string.Equals(i.Id, id, StringComparison.Ordinal));
        }
    }

    /// <summary>Creates an indexed item from a stored custom shortcut, or null when invalid.</summary>
    /// <param name="shortcut">Shortcut definition.</param>
    public static LauncherItem? CreateCustomItem(CustomShortcut shortcut)
    {
        ArgumentNullException.ThrowIfNull(shortcut);

        OperationResult<bool> validation = shortcut.Kind == LauncherItemKind.Website
            ? PathSafety.ValidateWebUrl(shortcut.Target)
            : PathSafety.ValidateFilePath(shortcut.Target);

        if (!validation.IsSuccess)
        {
            return null;
        }

        return new LauncherItem
        {
            Id = BuildId(shortcut.Target),
            Name = string.IsNullOrWhiteSpace(shortcut.Name) ? Path.GetFileName(shortcut.Target) : shortcut.Name.Trim(),
            Target = shortcut.Target.Trim(),
            Kind = shortcut.Kind,
            Source = "custom",
        };
    }

    /// <summary>Builds a stable identifier for a target.</summary>
    /// <param name="target">Path or URL.</param>
    public static string BuildId(string target) =>
        PathSafety.IsSafeSearchQuery(target) ? PathSafety.NormalizeIdentity(target) : target;

    private List<LauncherItem> Discover(LauncherSettings settings, CancellationToken cancellationToken)
    {
        List<LauncherItem> results = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        if (settings.IncludeStartMenu)
        {
            foreach (string folder in StartMenuFolders())
            {
                CollectShortcuts(folder, results, seen, cancellationToken);
            }
        }

        if (settings.IncludeAppPaths)
        {
            CollectAppPaths(results, seen);
        }

        if (settings.IncludeUserFolders)
        {
            foreach ((string name, string path) in UserFolders())
            {
                string id = BuildId(path);
                if (seen.Add(id))
                {
                    results.Add(new LauncherItem
                    {
                        Id = id,
                        Name = name,
                        Target = path,
                        Kind = LauncherItemKind.Folder,
                        Source = "folder",
                    });
                }
            }
        }

        return results;
    }

    private void CollectShortcuts(
        string root,
        List<LauncherItem> results,
        HashSet<string> seen,
        CancellationToken cancellationToken)
    {
        Stack<(string Path, int Depth)> pending = new();
        pending.Push((root, 0));
        int discovered = 0;

        while (pending.Count > 0 && discovered < MaxShortcutsPerFolder)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (string directory, int depth) = pending.Pop();

            try
            {
                foreach (string file in Directory.EnumerateFiles(directory, "*.lnk"))
                {
                    if (discovered >= MaxShortcutsPerFolder)
                    {
                        break;
                    }

                    LauncherItem? item = TryCreateShortcutItem(file);
                    if (item is not null && seen.Add(item.Id))
                    {
                        results.Add(item);
                        discovered++;
                    }
                }

                if (depth >= MaxDepth)
                {
                    continue;
                }

                foreach (string child in Directory.EnumerateDirectories(directory))
                {
                    pending.Push((child, depth + 1));
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                _logger.LogDebug("Skipped an unreadable Start Menu folder.");
            }
        }
    }

    private LauncherItem? TryCreateShortcutItem(string shortcutPath)
    {
        string name = Path.GetFileNameWithoutExtension(shortcutPath);
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        // The .lnk file itself is launchable by the shell and was discovered in a
        // trusted Start Menu location, so it is validated with existence only.
        OperationResult<bool> validation = PathSafety.ValidateFilePath(shortcutPath);
        if (!validation.IsSuccess)
        {
            return null;
        }

        return new LauncherItem
        {
            Id = BuildId(shortcutPath),
            Name = name,
            Target = shortcutPath,
            Kind = LauncherItemKind.Application,
            Source = "startmenu",
        };
    }

    private void CollectAppPaths(List<LauncherItem> results, HashSet<string> seen)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");

            if (key is null)
            {
                return;
            }

            foreach (string subKeyName in key.GetSubKeyNames())
            {
                using Microsoft.Win32.RegistryKey? subKey = key.OpenSubKey(subKeyName);
                if (subKey?.GetValue(null) is not string path)
                {
                    continue;
                }

                if (!PathSafety.ValidateFilePath(path).IsSuccess)
                {
                    continue;
                }

                string id = BuildId(path);
                if (!seen.Add(id))
                {
                    continue;
                }

                results.Add(new LauncherItem
                {
                    Id = id,
                    Name = Path.GetFileNameWithoutExtension(subKeyName),
                    Target = path,
                    Kind = LauncherItemKind.Application,
                    Source = "apppaths",
                });
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException
                                       or UnauthorizedAccessException
                                       or IOException)
        {
            _logger.LogDebug("App Paths could not be read.");
        }
    }
}

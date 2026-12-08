using System.IO;
namespace DesktopControlCenter.Core.Common;

/// <summary>
/// The well-known folders the application owns. Everything the user creates
/// stays inside <see cref="Root"/> so it can be backed up, exported or removed
/// as a single unit, and so it can never leak into a source checkout.
/// </summary>
public sealed class AppPaths
{
    /// <summary>Folder name of the application under the local application data directory.</summary>
    public const string RootFolderName = "DesktopControlCenter";

    /// <summary>Overrides the root folder. Used by tests and the portable build.</summary>
    private readonly string? _overrideRoot;

    /// <summary>Creates a path resolver rooted at <c>%LOCALAPPDATA%\DesktopControlCenter</c>.</summary>
    public AppPaths() => _overrideRoot = null;

    /// <summary>Creates a path resolver rooted at an explicit folder.</summary>
    /// <param name="rootOverride">Root folder to use instead of the local application data folder.</param>
    public AppPaths(string rootOverride)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootOverride);
        _overrideRoot = Path.GetFullPath(rootOverride);
    }

    /// <summary>Root folder containing every file the application owns.</summary>
    public string Root => _overrideRoot ?? DefaultRoot;

    /// <summary>Default root on Windows: <c>%LOCALAPPDATA%\DesktopControlCenter</c>.</summary>
    public static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create),
        RootFolderName);

    /// <summary>Folder containing the SQLite database.</summary>
    public string DatabaseFolder => Path.Combine(Root, "database");

    /// <summary>Full path of the SQLite database file.</summary>
    public string DatabaseFile => Path.Combine(DatabaseFolder, "desktop-control-center.db");

    /// <summary>Folder containing rolling log files.</summary>
    public string LogsFolder => Path.Combine(Root, "logs");

    /// <summary>Folder containing database backups.</summary>
    public string BackupsFolder => Path.Combine(Root, "backups");

    /// <summary>Folder used for derived, rebuildable data such as the launcher index.</summary>
    public string CacheFolder => Path.Combine(Root, "cache");

    /// <summary>Folder containing the JSON settings document.</summary>
    public string SettingsFolder => Path.Combine(Root, "settings");

    /// <summary>Full path of the JSON settings document.</summary>
    public string SettingsFile => Path.Combine(SettingsFolder, "settings.json");

    /// <summary>Creates every owned folder if it does not already exist.</summary>
    public void EnsureCreated()
    {
        foreach (string folder in new[]
                 {
                     Root, DatabaseFolder, LogsFolder, BackupsFolder, CacheFolder, SettingsFolder,
                 })
        {
            Directory.CreateDirectory(folder);
        }
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="candidate"/> resolves to a path
    /// inside <see cref="Root"/>. Used to reject paths that escape the sandbox.
    /// </summary>
    /// <param name="candidate">Path to test.</param>
    public bool IsInsideRoot(string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        string root = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string full;
        try
        {
            full = Path.GetFullPath(candidate);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }
}

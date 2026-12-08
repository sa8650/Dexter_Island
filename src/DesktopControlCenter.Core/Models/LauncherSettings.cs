namespace DesktopControlCenter.Core.Models;

/// <summary>Application launcher options.</summary>
public sealed class LauncherSettings
{
    /// <summary>Include Start Menu shortcuts in the search index.</summary>
    public bool IncludeStartMenu { get; set; } = true;

    /// <summary>Include registered application paths from the Windows App Paths key.</summary>
    public bool IncludeAppPaths { get; set; } = true;

    /// <summary>Include common user folders (Desktop, Documents, Downloads).</summary>
    public bool IncludeUserFolders { get; set; } = true;

    /// <summary>Maximum number of rows rendered in the result list.</summary>
    public int MaxResults { get; set; } = 40;

    /// <summary>Rebuild the shortcut index automatically at this interval in minutes. Zero disables it.</summary>
    public int IndexRefreshMinutes { get; set; } = 30;

    /// <summary>Number of recently launched items retained.</summary>
    public int RecentLimit { get; set; } = 24;
}

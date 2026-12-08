namespace DesktopControlCenter.Core.Models;

/// <summary>What happens when a launcher entry is activated.</summary>
public enum LauncherItemKind
{
    /// <summary>A program executable or Start Menu application shortcut.</summary>
    Application = 0,

    /// <summary>A folder.</summary>
    Folder = 1,

    /// <summary>A document or arbitrary file.</summary>
    File = 2,

    /// <summary>An http(s) URL opened in the default browser.</summary>
    Website = 3,
}

/// <summary>A launchable entry in the launcher index or the user's custom list.</summary>
public sealed class LauncherItem
{
    /// <summary>Stable identifier: the normalised target path, or the URL.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Display label.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Target path or URL. Always validated before use.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>Kind of entry.</summary>
    public LauncherItemKind Kind { get; set; }

    /// <summary>Optional working directory for process launches.</summary>
    public string? WorkingDirectory { get; set; }

    /// <summary>Where the item was discovered from, for diagnostics.</summary>
    public string Source { get; set; } = "index";

    /// <summary>True when the user pinned the entry to favourites.</summary>
    public bool IsFavorite { get; set; }

    /// <summary>Last time the entry was launched, if ever.</summary>
    public DateTimeOffset? LastUsedAt { get; set; }

    /// <summary>Number of recorded launches.</summary>
    public int UseCount { get; set; }
}

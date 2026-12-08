namespace DesktopControlCenter.Core.Models;

/// <summary>A single captured text clipboard entry.</summary>
public sealed class ClipboardEntry
{
    /// <summary>Database identity. Zero means "not yet persisted".</summary>
    public long Id { get; set; }

    /// <summary>Captured text.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>UTC capture timestamp.</summary>
    public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>True when the user has marked the entry as a favourite.</summary>
    public bool IsPinned { get; set; }

    /// <summary>SHA-256 of <see cref="Content"/>, used for de-duplication.</summary>
    public string ContentHash { get; set; } = string.Empty;

    /// <summary>Number of characters in the entry.</summary>
    public int Length => Content.Length;

    /// <summary>Single-line preview suitable for a list row.</summary>
    public string Preview
    {
        get
        {
            string flat = Content.Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal)
                .Trim();
            return flat.Length <= 120 ? flat : string.Concat(flat.AsSpan(0, 120), "…");
        }
    }
}

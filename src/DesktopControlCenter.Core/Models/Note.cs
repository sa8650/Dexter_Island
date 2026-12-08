namespace DesktopControlCenter.Core.Models;

/// <summary>A locally stored free-form note.</summary>
public sealed class Note
{
    /// <summary>Database identity. Zero means "not yet persisted".</summary>
    public long Id { get; set; }

    /// <summary>Note title, derived from the first line when left blank.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Full note body.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>UTC timestamp of the last edit.</summary>
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>True when the note has been pinned to the top of the list.</summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Returns the title to display: the explicit title when present, otherwise
    /// the first non-empty line of the body.
    /// </summary>
    public string DisplayTitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title))
            {
                return Title.Trim();
            }

            string? firstLine = Body
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();

            return string.IsNullOrWhiteSpace(firstLine) ? "Untitled note" : firstLine;
        }
    }

    /// <summary>First 160 characters of the body, used for list previews.</summary>
    public string Preview
    {
        get
        {
            string flat = Body.Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal)
                .Trim();
            return flat.Length <= 160 ? flat : string.Concat(flat.AsSpan(0, 160), "…");
        }
    }
}

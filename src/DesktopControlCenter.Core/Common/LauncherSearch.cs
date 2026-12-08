using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Common;

/// <summary>How well an item matched a query. Higher is better.</summary>
public enum MatchQuality
{
    /// <summary>No match.</summary>
    None = 0,

    /// <summary>Matched inside the target path only.</summary>
    Path = 1,

    /// <summary>A word inside the name matched at the start of a word.</summary>
    Word = 2,

    /// <summary>The name contains the query somewhere.</summary>
    Contains = 3,

    /// <summary>The name starts with the query.</summary>
    Prefix = 4,

    /// <summary>The name equals the query, ignoring case.</summary>
    Exact = 5,
}

/// <summary>
/// Ranking and filtering for the launcher.
/// </summary>
/// <remarks>
/// Matching happens in memory over an index that is built from a small set of
/// trusted folders, so a query is never used to walk the file system. That also
/// makes the ranking fully deterministic and unit-testable.
/// </remarks>
public static class LauncherSearch
{
    /// <summary>Scores how well <paramref name="item"/> matches <paramref name="query"/>.</summary>
    /// <param name="item">Candidate item.</param>
    /// <param name="query">User query.</param>
    public static MatchQuality Score(LauncherItem item, string? query)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (string.IsNullOrWhiteSpace(query))
        {
            return MatchQuality.Contains;
        }

        string term = query.Trim();

        if (item.Name.Equals(term, StringComparison.OrdinalIgnoreCase))
        {
            return MatchQuality.Exact;
        }

        if (item.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase))
        {
            return MatchQuality.Prefix;
        }

        // Word-boundary match ranks above a mid-word substring match, so "code"
        // finds "Visual Studio Code" ahead of "barcode".
        foreach (string word in item.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.StartsWith(term, StringComparison.OrdinalIgnoreCase))
            {
                return MatchQuality.Word;
            }
        }

        if (item.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return MatchQuality.Contains;
        }

        if (item.Target.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return MatchQuality.Path;
        }

        return MatchQuality.None;
    }

    /// <summary>
    /// Filters and ranks items for a query.
    /// </summary>
    /// <param name="items">Candidate items.</param>
    /// <param name="query">User query; blank returns favourites then recents.</param>
    /// <param name="favorites">Identifiers of favourite items.</param>
    /// <param name="limit">Maximum number of results.</param>
    public static IReadOnlyList<LauncherItem> Rank(
        IEnumerable<LauncherItem> items,
        string? query,
        IReadOnlySet<string>? favorites = null,
        int limit = 40)
    {
        ArgumentNullException.ThrowIfNull(items);

        HashSet<string> favourites = favorites is null ? [] : [.. favorites];

        if (string.IsNullOrWhiteSpace(query))
        {
            return items
                .OrderByDescending(i => favourites.Contains(i.Id))
                .ThenByDescending(i => i.LastUsedAt ?? DateTimeOffset.MinValue)
                .ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(Math.Max(1, limit))
                .ToList();
        }

        return items
            .Select(item => (Item: item, Quality: Score(item, query)))
            .Where(pair => pair.Quality != MatchQuality.None)
            .OrderByDescending(pair => pair.Quality)
            .ThenByDescending(pair => favourites.Contains(pair.Item.Id))
            .ThenByDescending(pair => pair.Item.UseCount)
            .ThenByDescending(pair => pair.Item.LastUsedAt ?? DateTimeOffset.MinValue)
            .ThenBy(pair => pair.Item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(Math.Max(1, limit))
            .Select(pair => pair.Item)
            .ToList();
    }
}

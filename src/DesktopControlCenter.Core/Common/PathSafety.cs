using System.Buffers;
using System.IO;

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Validation for every path or URL the launcher is asked to open. Keeping the
/// rules in one place means the UI, the launcher service and the tests cannot
/// disagree about what "safe to open" means.
/// </summary>
public static class PathSafety
{
    /// <summary>
    /// Characters that are never valid in a launchable path. Anything containing
    /// a shell metacharacter is rejected outright rather than escaped.
    /// </summary>
    private static readonly SearchValues<char> ForbiddenPathCharacters =
        SearchValues.Create(['\0', '\r', '\n', '"', '<', '>', '|', '*', '?']);

    /// <summary>Schemes that a website shortcut may use.</summary>
    private static readonly string[] AllowedWebSchemes = ["http", "https"];

    /// <summary>File extensions that are never launched, because they execute code implicitly.</summary>
    private static readonly string[] BlockedExtensions =
    [
        ".lnk.tmp", ".ps1", ".psm1", ".bat", ".cmd", ".vbs", ".vbe", ".js", ".jse",
        ".wsf", ".wsh", ".scr", ".pif", ".hta", ".cpl", ".msc", ".reg",
    ];

    /// <summary>Validates a file-system path that is about to be opened.</summary>
    /// <param name="path">Candidate path.</param>
    /// <param name="requireExists">Reject paths that do not currently exist.</param>
    /// <returns>Success, or a failure describing why the path is unsafe.</returns>
    public static OperationResult<bool> ValidateFilePath(string? path, bool requireExists = true)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return OperationResult.Fail("No path was supplied.");
        }

        string trimmed = path.Trim();

        if (trimmed.IndexOfAny(ForbiddenPathCharacters) >= 0)
        {
            return OperationResult.Fail("The path contains characters that are not allowed.");
        }

        if (!Path.IsPathFullyQualified(trimmed))
        {
            return OperationResult.Fail("The path must be absolute.");
        }

        string extension = Path.GetExtension(trimmed);
        if (!string.IsNullOrEmpty(extension) && BlockedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult.Fail($"Files of type '{extension}' are not launched by {Branding.ProductName}.");
        }

        string full;
        try
        {
            full = Path.GetFullPath(trimmed);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return OperationResult.Fail("The path is not well formed.");
        }

        // Reject device paths; they bypass normal file-system semantics.
        if (full.StartsWith(@"\\?\", StringComparison.Ordinal) ||
            full.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return OperationResult.Fail("Device paths are not supported.");
        }

        if (requireExists && !File.Exists(full) && !Directory.Exists(full))
        {
            return OperationResult.Fail("The file or folder no longer exists.");
        }

        return OperationResult.Ok();
    }

    /// <summary>Validates a web address for a website shortcut.</summary>
    /// <param name="url">Candidate URL.</param>
    public static OperationResult<bool> ValidateWebUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return OperationResult.Fail("No address was supplied.");
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri))
        {
            return OperationResult.Fail("The address is not a valid absolute URL.");
        }

        if (!AllowedWebSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult.Fail("Only http and https addresses can be opened as website shortcuts.");
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            return OperationResult.Fail("The address has no host name.");
        }

        return OperationResult.Ok();
    }

    /// <summary>
    /// Returns true when a search string is safe to pass to a launcher query.
    /// Queries are matched in memory, so this only rejects control characters
    /// that could corrupt a display or a log line.
    /// </summary>
    /// <param name="query">Search text.</param>
    public static bool IsSafeSearchQuery(string? query) =>
        query is null || query.All(c => !char.IsControl(c));

    /// <summary>Normalises a path for use as a stable identifier.</summary>
    /// <param name="path">Path to normalise.</param>
    public static string NormalizeIdentity(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        try
        {
            string full = Path.GetFullPath(path.Trim());
            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                       .ToUpperInvariant();
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path.Trim().ToUpperInvariant();
        }
    }
}

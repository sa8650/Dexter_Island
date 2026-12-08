using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Productivity.Clipboard;

/// <summary>The decision a policy makes about one clipboard capture attempt.</summary>
public enum CaptureDecision
{
    /// <summary>The text should be stored.</summary>
    Store = 0,

    /// <summary>Collection is disabled by the user.</summary>
    CollectionDisabled = 1,

    /// <summary>The text is empty or whitespace.</summary>
    Empty = 2,

    /// <summary>The text exceeds the configured maximum length.</summary>
    TooLong = 3,

    /// <summary>The text is identical to the most recent capture.</summary>
    Duplicate = 4,

    /// <summary>The text contains control characters only.</summary>
    Unusable = 5,
}

/// <summary>
/// Decides whether clipboard text should be recorded.
/// </summary>
/// <remarks>
/// This type deliberately contains no Windows API calls so the rules are
/// unit-testable. It also makes no claim about detecting passwords: a clipboard
/// cannot reliably distinguish a secret from ordinary text, and
/// docs/SECURITY.md says so explicitly.
/// </remarks>
public sealed class ClipboardCapturePolicy
{
    private string? _lastHash;

    /// <summary>Evaluates a candidate capture.</summary>
    /// <param name="text">Clipboard text.</param>
    /// <param name="settings">Current clipboard settings.</param>
    public CaptureDecision Evaluate(string? text, ClipboardSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!settings.Enabled)
        {
            return CaptureDecision.CollectionDisabled;
        }

        if (text is null)
        {
            return CaptureDecision.Empty;
        }

        if (settings.IgnoreWhitespace && string.IsNullOrWhiteSpace(text))
        {
            return CaptureDecision.Empty;
        }

        if (text.Length == 0)
        {
            return CaptureDecision.Empty;
        }

        if (text.Length > settings.MaxEntryLength)
        {
            return CaptureDecision.TooLong;
        }

        if (TextSanitizer.IsBlank(TextSanitizer.StripControlCharacters(text)))
        {
            return CaptureDecision.Unusable;
        }

        string hash = ContentHasher.Sha256Hex(text);
        if (string.Equals(hash, _lastHash, StringComparison.Ordinal))
        {
            return CaptureDecision.Duplicate;
        }

        _lastHash = hash;
        return CaptureDecision.Store;
    }

    /// <summary>Forgets the last captured content so the same text can be stored again.</summary>
    public void Reset() => _lastHash = null;
}

namespace DesktopControlCenter.Core.Models;

/// <summary>Clipboard history options. Collection is off until the user opts in.</summary>
public sealed class ClipboardSettings
{
    /// <summary>
    /// Master switch for clipboard collection. Disabled by default: the
    /// application must never read the clipboard without an explicit opt-in.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Maximum number of retained entries; the oldest are evicted first.</summary>
    public int RetentionLimit { get; set; } = 100;

    /// <summary>Ignore entries longer than this many characters.</summary>
    public int MaxEntryLength { get; set; } = 20_000;

    /// <summary>Ignore entries that look like file-system paths to secrets.</summary>
    public bool IgnoreWhenClipboardViewerPresent { get; set; } = true;

    /// <summary>Do not record whitespace-only clipboard content.</summary>
    public bool IgnoreWhitespace { get; set; } = true;
}

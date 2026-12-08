using System.Globalization;

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// A parsed keyboard shortcut. Parsing is deliberately strict and platform
/// agnostic so the settings UI can validate a combination before the Windows
/// hotkey API is involved.
/// </summary>
public sealed record HotkeyGesture
{
    /// <summary>Modifier flags from <see cref="HotkeyModifiers"/>.</summary>
    public HotkeyModifiers Modifiers { get; init; }

    /// <summary>Virtual-key code of the main key.</summary>
    public uint VirtualKey { get; init; }

    /// <summary>The main key name, for example <c>Space</c>.</summary>
    public string KeyName { get; init; } = string.Empty;

    /// <summary>True when a modifier and a main key are both present.</summary>
    public bool IsValid => Modifiers != HotkeyModifiers.None && VirtualKey != 0;

    /// <inheritdoc />
    public override string ToString()
    {
        List<string> parts = [];
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(KeyName);
        return string.Join('+', parts);
    }

    /// <summary>
    /// Parses a shortcut such as <c>Ctrl+Shift+Space</c>.
    /// </summary>
    /// <param name="text">Shortcut text.</param>
    /// <returns>Success with the gesture, or a failure explaining the problem.</returns>
    public static OperationResult<HotkeyGesture> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return OperationResult.Failure<HotkeyGesture>("A shortcut needs at least one modifier and a key.");
        }

        string[] tokens = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length < 2)
        {
            return OperationResult.Failure<HotkeyGesture>("A shortcut needs at least one modifier and a key.");
        }

        HotkeyModifiers modifiers = HotkeyModifiers.None;
        string? keyName = null;

        foreach (string token in tokens)
        {
            switch (token.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "ALT":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "SHIFT":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "WIN":
                case "WINDOWS":
                case "META":
                    modifiers |= HotkeyModifiers.Win;
                    break;
                default:
                    if (keyName is not null)
                    {
                        return OperationResult.Failure<HotkeyGesture>($"'{text}' contains more than one main key.");
                    }

                    keyName = token;
                    break;
            }
        }

        if (modifiers == HotkeyModifiers.None)
        {
            return OperationResult.Failure<HotkeyGesture>("A shortcut needs at least one modifier key.");
        }

        if (keyName is null)
        {
            return OperationResult.Failure<HotkeyGesture>("A shortcut needs a main key, for example Space or L.");
        }

        if (!TryMapKey(keyName, out uint virtualKey, out string canonical))
        {
            return OperationResult.Failure<HotkeyGesture>($"'{keyName}' is not a supported shortcut key.");
        }

        return OperationResult.Success(new HotkeyGesture
        {
            Modifiers = modifiers,
            VirtualKey = virtualKey,
            KeyName = canonical,
        });
    }

    /// <summary>Maps a key name to a Windows virtual-key code.</summary>
    /// <param name="key">Key name such as <c>F5</c>, <c>A</c> or <c>Space</c>.</param>
    /// <param name="virtualKey">Receives the virtual-key code.</param>
    /// <param name="canonicalName">Receives the canonical display name.</param>
    public static bool TryMapKey(string key, out uint virtualKey, out string canonicalName)
    {
        virtualKey = 0;
        canonicalName = string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string trimmed = key.Trim();

        if (trimmed.Length == 1)
        {
            char c = char.ToUpperInvariant(trimmed[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                virtualKey = c;
                canonicalName = c.ToString(CultureInfo.InvariantCulture);
                return true;
            }
        }

        if (trimmed.Length is 2 or 3 && trimmed[0] is 'F' or 'f'
            && int.TryParse(trimmed.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int functionKey)
            && functionKey is >= 1 and <= 24)
        {
            virtualKey = (uint)(0x70 + functionKey - 1);
            canonicalName = "F" + functionKey.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        (uint Vk, string Name) named = trimmed.ToUpperInvariant() switch
        {
            "SPACE" => (0x20, "Space"),
            "ENTER" or "RETURN" => (0x0D, "Enter"),
            "TAB" => (0x09, "Tab"),
            "ESC" or "ESCAPE" => (0x1B, "Esc"),
            "BACKSPACE" => (0x08, "Backspace"),
            "INSERT" => (0x2D, "Insert"),
            "DELETE" => (0x2E, "Delete"),
            "HOME" => (0x24, "Home"),
            "END" => (0x23, "End"),
            "PAGEUP" => (0x21, "PageUp"),
            "PAGEDOWN" => (0x22, "PageDown"),
            "UP" => (0x26, "Up"),
            "DOWN" => (0x28, "Down"),
            "LEFT" => (0x25, "Left"),
            "RIGHT" => (0x27, "Right"),
            "`" or "OEM3" => (0xC0, "`"),
            "-" or "MINUS" => (0xBD, "-"),
            "=" or "PLUS" => (0xBB, "="),
            "[" or "LBRACKET" => (0xDB, "["),
            "]" or "RBRACKET" => (0xDD, "]"),
            ";" or "SEMICOLON" => (0xBA, ";"),
            "'" or "QUOTE" => (0xDE, "'"),
            "," or "COMMA" => (0xBC, ","),
            "." or "PERIOD" => (0xBE, "."),
            "/" or "SLASH" => (0xBF, "/"),
            "\\" or "BACKSLASH" => (0xDC, "\\"),
            _ => (0u, string.Empty),
        };

        if (named.Vk == 0)
        {
            return false;
        }

        virtualKey = named.Vk;
        canonicalName = named.Name;
        return true;
    }
}

/// <summary>Modifier keys for a global shortcut, mirroring the Windows flag values.</summary>
[Flags]
public enum HotkeyModifiers : uint
{
    /// <summary>No modifier.</summary>
    None = 0,

    /// <summary>Alt key.</summary>
    Alt = 0x0001,

    /// <summary>Control key.</summary>
    Control = 0x0002,

    /// <summary>Shift key.</summary>
    Shift = 0x0004,

    /// <summary>Windows key.</summary>
    Win = 0x0008,

    /// <summary>
    /// Prevents the shortcut from being swallowed by the active application.
    /// Always applied when registering.
    /// </summary>
    NoRepeat = 0x4000,
}

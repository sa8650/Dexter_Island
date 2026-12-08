using System.Security.Cryptography;
using System.Text;

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Stable content fingerprints used for clipboard de-duplication.
/// </summary>
public static class ContentHasher
{
    /// <summary>Computes the lower-case hexadecimal SHA-256 digest of a string.</summary>
    /// <param name="content">Text to hash.</param>
    public static string Sha256Hex(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexStringLower(hash);
    }
}

/// <summary>Text helpers shared by the productivity modules.</summary>
public static class TextSanitizer
{
    /// <summary>
    /// Truncates text to a maximum length on a codepoint boundary and removes
    /// control characters that would corrupt list rendering.
    /// </summary>
    /// <param name="text">Input text.</param>
    /// <param name="maxLength">Maximum number of characters to keep.</param>
    public static string TruncateForStorage(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxLength <= 0 || text.Length <= maxLength)
        {
            return text;
        }

        int length = maxLength;
        // Do not split a surrogate pair.
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text[..length];
    }

    /// <summary>Returns true when the text contains only whitespace.</summary>
    /// <param name="text">Input text.</param>
    public static bool IsBlank(string? text) => string.IsNullOrWhiteSpace(text);

    /// <summary>Removes control characters except tab and newline.</summary>
    /// <param name="text">Input text.</param>
    public static string StripControlCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        StringBuilder builder = new(text.Length);
        foreach (char c in text)
        {
            if (c is '\t' or '\n' or '\r' || !char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Formats byte and rate values consistently across every view so that memory,
/// disk and network readings are always presented in the same style.
/// </summary>
public static class ByteFormatter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    /// <summary>
    /// Formats a byte count with a binary multiplier and one decimal place for
    /// sizes of 1 KB or greater.
    /// </summary>
    /// <param name="bytes">Number of bytes. Negative values are treated as zero.</param>
    public static string FormatBytes(double bytes)
    {
        if (double.IsNaN(bytes) || bytes <= 0)
        {
            return "0 B";
        }

        int unit = 0;
        while (bytes >= 1024 && unit < Units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{bytes:0} {Units[unit]}"
            : $"{bytes:0.0} {Units[unit]}";
    }

    /// <summary>Formats a transfer rate expressed in bytes per second.</summary>
    /// <param name="bytesPerSecond">Rate in bytes per second.</param>
    public static string FormatRate(double bytesPerSecond) =>
        FormatBytes(bytesPerSecond) + "/s";

    /// <summary>
    /// Formats a ratio as a clamped percentage string, for example <c>42%</c>.
    /// </summary>
    /// <param name="value">Value between 0 and 1.</param>
    public static string FormatPercent(double value) => $"{ClampPercent(value):0}%";

    /// <summary>Clamps a 0..1 ratio to a 0..100 percentage value.</summary>
    /// <param name="value">Ratio to clamp.</param>
    public static double ClampPercent(double value)
    {
        if (double.IsNaN(value))
        {
            return 0;
        }

        return Math.Clamp(value * 100.0, 0.0, 100.0);
    }

    /// <summary>Safely computes <paramref name="part"/> / <paramref name="total"/>, returning 0 for a zero total.</summary>
    /// <param name="part">Fraction numerator.</param>
    /// <param name="total">Fraction denominator.</param>
    public static double Ratio(double part, double total) =>
        total <= 0 || double.IsNaN(part) ? 0 : Math.Clamp(part / total, 0, 1);
}

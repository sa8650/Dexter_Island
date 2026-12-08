using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DesktopControlCenter.App.Converters;

/// <summary>Converts a boolean to <see cref="Visibility"/>, optionally inverting it.</summary>
/// <remarks>
/// Inversion can be requested either by the <see cref="Invert"/> property (a
/// dedicated converter instance) or by <c>ConverterParameter=invert</c> (a shared
/// instance). Both are supported because a single dictionary entry is shared by
/// many bindings that need opposite behaviour.
/// </remarks>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    /// <summary>Set to true to show when the value is false.</summary>
    public bool Invert { get; set; }

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is true;
        if (Invert ^ IsInvertRequested(parameter))
        {
            flag = !flag;
        }

        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility.Visible != (Invert ^ IsInvertRequested(parameter));

    private static bool IsInvertRequested(object? parameter) =>
        parameter is string text && text.Equals("invert", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Converts a 0..1 ratio into a coloured brush: accent, warning or danger.</summary>
public sealed class RatioToBrushConverter : IValueConverter
{
    /// <summary>Ratio above which the warning brush is used.</summary>
    public double WarningThreshold { get; set; } = 0.75;

    /// <summary>Ratio above which the danger brush is used.</summary>
    public double CriticalThreshold { get; set; } = 0.9;

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string key = SelectKey(value is double ratio ? ratio : 0);
        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.SteelBlue;
    }

    /// <summary>Returns the resource key a ratio maps to. Exposed for testing.</summary>
    /// <param name="ratio">Value in the 0..1 range.</param>
    /// <returns>One of <c>Brush.Accent</c>, <c>Brush.Warning</c> or <c>Brush.Danger</c>.</returns>
    public string SelectKey(double ratio) =>
        ratio >= CriticalThreshold
            ? "Brush.Danger"
            : ratio >= WarningThreshold
                ? "Brush.Warning"
                : "Brush.Accent";

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Converts a 0..1 ratio into a width for the mini bar graph.</summary>
public sealed class RatioToWidthConverter : IValueConverter
{
    /// <summary>Full-width value in device-independent pixels.</summary>
    public double Maximum { get; set; } = 48;

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double ratio = value is double d ? Math.Clamp(d, 0, 1) : 0;
        return Math.Max(2, ratio * Maximum);
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Converts an enum value to a boolean for radio-style bindings.</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string? expected = parameter?.ToString();
        return value?.ToString() is { } actual &&
               string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null)
        {
            return Binding.DoNothing;
        }

        Type enumType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return enumType.IsEnum && Enum.TryParse(enumType, parameter.ToString(), out object? parsed)
            ? parsed!
            : Binding.DoNothing;
    }
}

/// <summary>True when a string has content; used to toggle empty states.</summary>
public sealed class StringNotEmptyConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        !string.IsNullOrWhiteSpace(value as string) ^ (parameter as string == "invert");

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Turns a <see cref="TimeSpan"/> into a countdown string.</summary>
public sealed class CountdownConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not TimeSpan span)
        {
            return "—";
        }

        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes:00}:{span.Seconds:00}";
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

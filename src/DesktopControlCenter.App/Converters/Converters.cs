using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using DesktopControlCenter.Core.Models;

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

/// <summary>Inverts a boolean without changing its type.</summary>
public sealed class InverseBoolToBoolConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;
}

/// <summary>Shows an element only when the bound value is null (or not null).</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    /// <summary>Set to true to show when the value is not null.</summary>
    public bool Invert { get; set; }

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isNull = value is null;
        bool show = Invert ? !isNull : isNull;
        return show ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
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

/// <summary>True when the bound <see cref="Breakpoint"/> equals the parameter.</summary>
public sealed class BreakpointEqualsConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Breakpoint actual &&
        parameter is string expected &&
        Enum.TryParse(expected, ignoreCase: true, out Breakpoint target) &&
        actual == target;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

/// <summary>True when the bound <see cref="Breakpoint"/> is at least the parameter.</summary>
/// <remarks>
/// Used for "wide-only" content such as a second column, which must also show on
/// anything wider than the requested breakpoint.
/// </remarks>
public sealed class BreakpointAtLeastConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Breakpoint actual &&
        parameter is string expected &&
        Enum.TryParse(expected, ignoreCase: true, out Breakpoint minimum) &&
        actual >= minimum;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

/// <summary>
/// Maps a boolean to the literal <c>"Selected"</c> tag, or to nothing at all.
/// </summary>
/// <remarks>
/// The shared button styles drive their active state from a single
/// <c>Trigger Property="Tag" Value="Selected"</c>. Buttons whose selected state is
/// computed by the view model therefore need a way to turn a boolean into that
/// tag; this converter is it. Returning <see cref="DependencyProperty.UnsetValue"/>
/// keeps the tag unset when the button is not selected, so the trigger simply does
/// not fire.
/// </remarks>
public sealed class SelectedTagConverter : IValueConverter
{
    /// <summary>The tag value the shared styles look for.</summary>
    public const string SelectedTag = "Selected";

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? SelectedTag : DependencyProperty.UnsetValue;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Turns a boolean into an on/off action label, for toggle buttons.</summary>
/// <remarks>
/// A button labelled simply "Collect" leaves the user guessing whether it starts
/// or stops collection. The label states the current state instead.
/// </remarks>
public sealed class OnOffLabelConverter : IValueConverter
{
    /// <summary>Text shown when the value is true.</summary>
    public string OnLabel { get; set; } = "Collecting";

    /// <summary>Text shown when the value is false.</summary>
    public string OffLabel { get; set; } = "Start collecting";

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? OnLabel : OffLabel;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Maps an enum value to the selected tag when it matches the converter
/// parameter, so radio-style buttons share the one active-state trigger.
/// </summary>
public sealed class EnumToTagConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value?.ToString() is { } actual &&
        string.Equals(actual, parameter?.ToString(), StringComparison.OrdinalIgnoreCase)
            ? SelectedTagConverter.SelectedTag
            : DependencyProperty.UnsetValue;

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Packages a module row and a move offset into one command parameter.
/// </summary>
/// <remarks>
/// <c>ICommand.Execute</c> accepts a single argument, and the move-up / move-down
/// buttons differ only by direction. Bundling the row and the offset keeps that a
/// single command instead of two near-identical ones.
/// </remarks>
public sealed class ModuleMoveConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is not [var module, var offsetValue] || module is null)
        {
            return DependencyProperty.UnsetValue;
        }

        int offset = offsetValue switch
        {
            int number => number,
            string text when int.TryParse(text, CultureInfo.InvariantCulture, out int parsed) => parsed,
            _ => 0,
        };

        return new ModuleMoveRequest(module, offset);
    }

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>A module row paired with the direction to move it.</summary>
/// <param name="Module">Row to move.</param>
/// <param name="Offset">Negative to move left, positive to move right.</param>
public sealed record ModuleMoveRequest(object Module, int Offset);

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

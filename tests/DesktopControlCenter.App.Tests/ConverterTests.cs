using System.Globalization;
using System.Windows;
using System.Windows.Data;
using DesktopControlCenter.App.Converters;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Value-converter behaviour. These are small classes but every view depends on
/// them, and a silent inversion bug is invisible at compile time.
/// </summary>
public sealed class ConverterTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Fact]
    public void BoolToVisibility_TrueIsVisible()
    {
        BoolToVisibilityConverter converter = new();

        Assert.Equal(Visibility.Visible, converter.Convert(true, typeof(Visibility), null!, Culture));
        Assert.Equal(Visibility.Collapsed, converter.Convert(false, typeof(Visibility), null!, Culture));
    }

    [Fact]
    public void BoolToVisibility_InvertPropertyFlipsTheResult()
    {
        BoolToVisibilityConverter converter = new() { Invert = true };

        Assert.Equal(Visibility.Collapsed, converter.Convert(true, typeof(Visibility), null!, Culture));
        Assert.Equal(Visibility.Visible, converter.Convert(false, typeof(Visibility), null!, Culture));
    }

    [Fact]
    public void BoolToVisibility_InvertParameterFlipsTheResult()
    {
        // Views rely on a shared converter instance and pass "invert" as the
        // parameter; if this regresses, empty states never collapse.
        BoolToVisibilityConverter converter = new();

        Assert.Equal(Visibility.Collapsed, converter.Convert(true, typeof(Visibility), "invert", Culture));
        Assert.Equal(Visibility.Visible, converter.Convert(false, typeof(Visibility), "invert", Culture));
    }

    [Fact]
    public void BoolToVisibility_NullIsNotVisible()
    {
        BoolToVisibilityConverter converter = new();

        Assert.Equal(Visibility.Collapsed, converter.Convert(null!, typeof(Visibility), null!, Culture));
    }

    [Theory]
    [InlineData(0.10, "Brush.Accent")]
    [InlineData(0.74, "Brush.Accent")]
    [InlineData(0.75, "Brush.Warning")]
    [InlineData(0.89, "Brush.Warning")]
    [InlineData(0.90, "Brush.Danger")]
    [InlineData(1.00, "Brush.Danger")]
    public void RatioToBrush_UsesDocumentedThresholds(double ratio, string expectedKey)
    {
        RatioToBrushConverter converter = new();

        Assert.Equal(expectedKey, converter.SelectKey(ratio));
    }

    [Theory]
    [InlineData(0.0, 2.0)]
    [InlineData(0.5, 24.0)]
    [InlineData(1.0, 48.0)]
    [InlineData(2.0, 48.0)]
    public void RatioToWidth_ClampsAndKeepsAMinimum(double ratio, double expected)
    {
        RatioToWidthConverter converter = new() { Maximum = 48 };

        Assert.Equal(expected, converter.Convert(ratio, typeof(double), null!, Culture));
    }

    [Theory]
    [InlineData("Pending", true)]
    [InlineData("pending", true)]
    [InlineData("Completed", false)]
    public void EnumEquals_ComparesNamesCaseInsensitively(string parameter, bool expected)
    {
        EnumEqualsConverter converter = new();

        Assert.Equal(expected, converter.Convert(TaskFilterKind.Pending, typeof(bool), parameter, Culture));
    }

    [Fact]
    public void StringNotEmpty_HandlesBlankAndInvertedCases()
    {
        StringNotEmptyConverter converter = new();

        Assert.Equal(false, converter.Convert(null!, typeof(bool), null!, Culture));
        Assert.Equal(false, converter.Convert("   ", typeof(bool), null!, Culture));
        Assert.Equal(true, converter.Convert("code", typeof(bool), null!, Culture));
        Assert.Equal(true, converter.Convert("", typeof(bool), "invert", Culture));
        Assert.Equal(false, converter.Convert("code", typeof(bool), "invert", Culture));
    }

    [Fact]
    public void Countdown_FormatsMinutesAndHours()
    {
        CountdownConverter converter = new();

        Assert.Equal("01:05", converter.Convert(TimeSpan.FromSeconds(65), typeof(string), null!, Culture));
        Assert.Equal("1:01:01", converter.Convert(TimeSpan.FromSeconds(3661), typeof(string), null!, Culture));
        Assert.Equal("—", converter.Convert(null!, typeof(string), null!, Culture));
    }

    private enum TaskFilterKind
    {
        Pending,
        Completed,
    }
}

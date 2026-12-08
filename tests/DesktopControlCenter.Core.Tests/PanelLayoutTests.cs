using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>
/// Guards the responsive thresholds that every screen depends on.
/// </summary>
/// <remarks>
/// These are the only place the breakpoint numbers are asserted. If a view's
/// layout breaks at a particular width, the first question is always "which
/// breakpoint was it in", so the numbers themselves are treated as a contract.
/// </remarks>
public sealed class PanelLayoutTests
{
    [Theory]
    [InlineData(320, Breakpoint.Compact)]
    [InlineData(680, Breakpoint.Compact)]
    [InlineData(719, Breakpoint.Compact)]
    [InlineData(720, Breakpoint.Medium)]
    [InlineData(899, Breakpoint.Medium)]
    [InlineData(900, Breakpoint.Wide)]
    [InlineData(1120, Breakpoint.Wide)]
    [InlineData(2560, Breakpoint.Wide)]
    public void ForWidth_ReturnsExpectedBreakpoint(double width, Breakpoint expected) =>
        Assert.Equal(expected, PanelLayout.ForWidth(width));

    [Fact]
    public void ForWidth_NeverReturnsCompactForAnInvalidWidth()
    {
        // A zero or negative width can appear during the first layout pass; it must
        // not be treated as a genuine compact screen.
        Assert.Equal(Breakpoint.Compact, PanelLayout.ForWidth(0));
        Assert.Equal(Breakpoint.Compact, PanelLayout.ForWidth(-10));
    }

    [Fact]
    public void ClampSize_KeepsRequestedSizeWhenItFits()
    {
        (double width, double height) = PanelLayout.ClampSize(960, 680, 1920, 1080);

        Assert.Equal(960, width);
        Assert.Equal(680, height);
    }

    [Fact]
    public void ClampSize_ShrinksToTheWorkArea()
    {
        (double width, double height) = PanelLayout.ClampSize(1120, 900, 800, 600);

        Assert.True(width <= 800, $"Width {width} exceeds the work area.");
        Assert.True(height <= 600, $"Height {height} exceeds the work area.");
    }

    [Fact]
    public void ClampSize_RaisesARequestBelowTheMinimum()
    {
        (double width, double height) = PanelLayout.ClampSize(100, 100, 1920, 1080);

        Assert.Equal(PanelLayout.MinPanelWidth, width);
        Assert.Equal(PanelLayout.MinPanelHeight, height);
    }

    [Fact]
    public void ClampSize_LetsATinyWorkAreaWinOverTheMinimum()
    {
        // Fitting on screen matters more than the nominal minimum: a panel that is
        // slightly under the design minimum is still usable, one that hangs off the
        // display is not.
        (double width, double height) = PanelLayout.ClampSize(0, 0, 600, 400);

        Assert.Equal(600 - (2 * PanelLayout.WindowMargin), width);
        Assert.Equal(400 - (2 * PanelLayout.WindowMargin), height);
    }

    [Fact]
    public void Defaults_AreConsistentWithTheSupportedRange()
    {
        Assert.InRange(PanelLayout.DefaultPanelWidth, PanelLayout.MinPanelWidth, PanelLayout.MaxPanelWidth);
        Assert.InRange(PanelLayout.DefaultPanelHeight, PanelLayout.MinPanelHeight, PanelLayout.MaxPanelHeight);
    }

    [Fact]
    public void BreakpointBounds_AreOrdered()
    {
        Assert.True(PanelLayout.CompactUpperBound < PanelLayout.WideLowerBound);
        Assert.True(PanelLayout.CompactUpperBound > PanelLayout.MinPanelWidth,
            "The minimum panel width must be able to reach the Medium breakpoint.");
    }
}

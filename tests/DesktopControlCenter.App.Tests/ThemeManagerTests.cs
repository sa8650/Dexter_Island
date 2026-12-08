using DesktopControlCenter.App.Themes;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Guards preset resolution and the mapping from a preset to its dictionary.
/// </summary>
/// <remarks>
/// These run without a window: <see cref="ThemeManager.Resolve"/> and
/// <see cref="ThemeManager.SourceFor"/> are pure functions, which is exactly why
/// the resolution logic lives there and not in the window.
/// </remarks>
public sealed class ThemeManagerTests
{
    [Theory]
    [InlineData(ThemePreset.PureBlack)]
    [InlineData(ThemePreset.EmberDark)]
    [InlineData(ThemePreset.Vivid)]
    [InlineData(ThemePreset.Silver)]
    public void Resolve_LeavesAConcretePresetAlone(ThemePreset preset)
    {
        Assert.Equal(preset, ThemeManager.Resolve(preset, systemPrefersLight: false));
        Assert.Equal(preset, ThemeManager.Resolve(preset, systemPrefersLight: true));
    }

    [Fact]
    public void Resolve_MapsSystemOntoALightOrDarkPreset()
    {
        Assert.Equal(ThemePreset.PureBlack, ThemeManager.Resolve(ThemePreset.System, systemPrefersLight: false));
        Assert.Equal(ThemePreset.Silver, ThemeManager.Resolve(ThemePreset.System, systemPrefersLight: true));
    }

    [Fact]
    public void Resolve_NeverReturnsSystem()
    {
        // System is a preference, not a palette: nothing may try to load a
        // dictionary for it.
        foreach (ThemePreset preset in Enum.GetValues<ThemePreset>())
        {
            Assert.NotEqual(ThemePreset.System, ThemeManager.Resolve(preset, systemPrefersLight: false));
            Assert.NotEqual(ThemePreset.System, ThemeManager.Resolve(preset, systemPrefersLight: true));
        }
    }

    [Theory]
    [InlineData(ThemePreset.PureBlack, "Themes/Colors.PureBlack.xaml")]
    [InlineData(ThemePreset.EmberDark, "Themes/Colors.EmberDark.xaml")]
    [InlineData(ThemePreset.Vivid, "Themes/Colors.Vivid.xaml")]
    [InlineData(ThemePreset.Silver, "Themes/Colors.Silver.xaml")]
    public void SourceFor_ReturnsThePresetDictionary(ThemePreset preset, string expected) =>
        Assert.Equal(expected, ThemeManager.SourceFor(preset));

    [Fact]
    public void SourceFor_ResolvesSystemToADarkPreset()
    {
        // Without a window there is no system preference to consult, so the
        // fallback must be a valid, dark dictionary rather than null or a throw.
        string source = ThemeManager.SourceFor(ThemePreset.System);

        Assert.Equal("Themes/Colors.PureBlack.xaml", source);
    }

    [Fact]
    public void EveryPresetHasADistinctDictionary()
    {
        string[] sources = [.. Enum.GetValues<ThemePreset>()
            .Where(preset => preset != ThemePreset.System)
            .Select(ThemeManager.SourceFor)];

        Assert.Equal(sources.Length, sources.Distinct(StringComparer.Ordinal).Count());
    }
}

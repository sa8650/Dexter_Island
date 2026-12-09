using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>Guards the settings ranges that the whole application relies on.</summary>
public sealed class SettingsValidatorTests
{
    [Fact]
    public void Normalize_NullInput_ReturnsDefaults()
    {
        AppSettings settings = SettingsValidator.Normalize(null);

        Assert.Equal(ThemePreset.PureBlack, settings.Panel.Theme);
        Assert.Equal(PanelAnchor.TopCenter, settings.Panel.Anchor);
        Assert.Equal("Ctrl+Shift+Space", settings.Panel.GlobalHotkey);
    }

    [Fact]
    public void Normalize_ClipboardIsOffByDefault()
    {
        AppSettings settings = SettingsValidator.Normalize(new AppSettings());

        Assert.False(settings.Clipboard.Enabled);
    }

    [Theory]
    [InlineData(10, SettingsValidator.MinSampleIntervalMs)]
    [InlineData(2_000, 2_000)]
    [InlineData(120_000, SettingsValidator.MaxSampleIntervalMs)]
    public void Normalize_ClampsSampleInterval(int input, int expected)
    {
        AppSettings settings = SettingsValidator.Normalize(new AppSettings
        {
            Monitor = new MonitorSettings { SampleIntervalMs = input },
        });

        Assert.Equal(expected, settings.Monitor.SampleIntervalMs);
    }

    [Theory]
    [InlineData(1, SettingsValidator.MinClipboardRetention)]
    [InlineData(500, 500)]
    [InlineData(10_000, SettingsValidator.MaxClipboardRetention)]
    public void Normalize_ClampsRetention(int input, int expected)
    {
        AppSettings settings = new()
        {
            Clipboard = new ClipboardSettings { RetentionLimit = input },
        };

        SettingsValidator.Normalize(settings);

        Assert.Equal(expected, settings.Clipboard.RetentionLimit);
    }

    [Fact]
    public void Normalize_CustomAnchorWithoutCoordinates_FallsBackToTopCenter()
    {
        AppSettings settings = new()
        {
            Panel = new PanelSettings { Anchor = PanelAnchor.Custom },
        };

        SettingsValidator.Normalize(settings);

        Assert.Equal(PanelAnchor.TopCenter, settings.Panel.Anchor);
    }

    [Fact]
    public void Normalize_KeepsValidCustomAnchor()
    {
        AppSettings settings = new()
        {
            Panel = new PanelSettings { Anchor = PanelAnchor.Custom, CustomX = 120, CustomY = 40 },
        };

        SettingsValidator.Normalize(settings);

        Assert.Equal(PanelAnchor.Custom, settings.Panel.Anchor);
    }

    [Fact]
    public void Normalize_BlankHotkey_UsesFallback()
    {
        AppSettings settings = new()
        {
            Panel = new PanelSettings { GlobalHotkey = "   " },
        };

        SettingsValidator.Normalize(settings);

        Assert.Equal("Ctrl+Shift+Space", settings.Panel.GlobalHotkey);
    }
}

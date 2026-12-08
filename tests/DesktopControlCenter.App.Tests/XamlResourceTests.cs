using System.Windows;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Resource-dictionary tests. These run on an STA thread and only require a
/// message pump for WPF object construction, not an interactive desktop, so they
/// are part of the normal automated suite.
/// </summary>
public sealed class XamlResourceTests
{
    private static readonly string[] RequiredBrushes =
    [
        "Brush.Accent", "Brush.AccentSoft", "Brush.Surface", "Brush.SurfaceRaised",
        "Brush.SurfaceSunken", "Brush.Border", "Brush.BorderStrong", "Brush.Text",
        "Brush.TextMuted", "Brush.TextFaint", "Brush.Success", "Brush.Warning",
        "Brush.Danger", "Brush.Overlay", "Brush.OnAccent",
    ];

    private static readonly string[] RequiredTokens =
    [
        "Space.Xs", "Space.Sm", "Space.Md", "Space.Lg", "Space.Xl",
        "Radius.Sm", "Radius.Md", "Radius.Lg", "Radius.Xl", "Radius.Pill",
        "Font.Ui", "Font.Display", "Font.Mono",
        "FontSize.Caption", "FontSize.Body", "FontSize.Title",
        "Effect.ShadowSm", "Effect.ShadowMd", "Effect.ShadowLg",
    ];

    [Fact]
    public void LightAndDarkThemes_ShareTheSameBrushKeys()
    {
        List<string> light = LoadKeys("Themes/Colors.Light.xaml");
        List<string> dark = LoadKeys("Themes/Colors.Dark.xaml");

        Assert.Equal(light.OrderBy(k => k), dark.OrderBy(k => k));
        Assert.All(RequiredBrushes, key => Assert.Contains(key, light));
    }

    [Fact]
    public void BothThemes_DefineEveryRequiredBrush()
    {
        foreach (string theme in new[] { "Themes/Colors.Light.xaml", "Themes/Colors.Dark.xaml" })
        {
            List<string> keys = LoadKeys(theme);
            foreach (string brush in RequiredBrushes)
            {
                Assert.True(keys.Contains(brush), $"{theme} is missing {brush}");
            }
        }
    }

    [Fact]
    public void Tokens_DefineEveryRequiredValue()
    {
        List<string> keys = LoadKeys("Themes/Tokens.xaml");

        foreach (string token in RequiredTokens)
        {
            Assert.True(keys.Contains(token), $"Tokens.xaml is missing {token}");
        }
    }

    [Fact]
    public void ControlsDictionary_Loads()
    {
        List<string> keys = LoadKeys("Themes/Controls.xaml");

        Assert.Contains("Card", keys);
        Assert.Contains("Button.Accent", keys);
        Assert.Contains("Text.SectionTitle", keys);
    }

    private static List<string> LoadKeys(string relativeUri)
    {
        List<string> keys = [];
        RunOnStaThread(() =>
        {
            ResourceDictionary dictionary = new()
            {
                Source = new Uri($"pack://application:,,,/DesktopControlCenter;component/{relativeUri}", UriKind.Absolute),
            };

            keys.AddRange(dictionary.Keys.Cast<object>().Select(k => k.ToString() ?? string.Empty));
        });

        return keys;
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));

        if (failure is not null)
        {
            throw new InvalidOperationException("The resource dictionary could not be loaded.", failure);
        }
    }
}

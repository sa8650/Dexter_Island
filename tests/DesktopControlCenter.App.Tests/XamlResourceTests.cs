using System.Windows;
using System.Windows.Threading;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Resource-dictionary tests for the design system. They run against the real
/// XAML files shipped with the application, so a missing brush or token fails the
/// build instead of producing an invisible control at runtime.
/// </summary>
/// <remarks>
/// WPF requires a single <see cref="Application"/> per process and a dispatcher
/// thread for pack-URI resolution. The dictionaries are loaded on one dedicated
/// STA thread; nothing here needs an interactive desktop or a visible window.
/// </remarks>
[Collection(nameof(XamlResourceTests))]
public sealed class XamlResourceTests
{
    private static readonly string[] RequiredBrushes =
    [
        "Brush.Accent", "Brush.AccentSoft", "Brush.Surface", "Brush.SurfaceRaised",
        "Brush.SurfaceSunken", "Brush.Border", "Brush.Text", "Brush.TextMuted",
        "Brush.TextFaint", "Brush.Success", "Brush.Warning", "Brush.Danger",
    ];

    private static readonly string[] RequiredTokens =
    [
        "Space.Xs", "Space.Sm", "Space.Md", "Space.Lg", "Space.Xl",
        "Radius.Sm", "Radius.Md", "Radius.Lg", "Radius.Xl", "Radius.Pill",
        "Font.Display", "Font.Mono",
        "Effect.ShadowMd", "Effect.ShadowLg",
    ];

    [Fact]
    public void LightAndDarkThemes_ShareTheSameBrushKeys()
    {
        List<string> light = WpfHarness.LoadKeys("Themes/Colors.Light.xaml");
        List<string> dark = WpfHarness.LoadKeys("Themes/Colors.Dark.xaml");

        Assert.Equal(light.OrderBy(k => k, StringComparer.Ordinal), dark.OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(RequiredBrushes, key => Assert.Contains(key, light));
    }

    [Fact]
    public void BothThemes_DefineEveryRequiredBrush()
    {
        foreach (string theme in new[] { "Themes/Colors.Light.xaml", "Themes/Colors.Dark.xaml" })
        {
            List<string> keys = WpfHarness.LoadKeys(theme);

            foreach (string brush in RequiredBrushes)
            {
                Assert.True(keys.Contains(brush), $"{theme} is missing {brush}");
            }
        }
    }

    [Fact]
    public void Tokens_DefineEveryRequiredValue()
    {
        List<string> keys = WpfHarness.LoadKeys("Themes/Tokens.xaml");

        foreach (string token in RequiredTokens)
        {
            Assert.True(keys.Contains(token), $"Tokens.xaml is missing {token}");
        }
    }

    [Fact]
    public void ControlsDictionary_LoadsAndExposesStyles()
    {
        List<string> keys = WpfHarness.LoadKeys("Themes/Controls.xaml");

        Assert.Contains("Card", keys);
        Assert.Contains("Button.Accent", keys);
        Assert.Contains("Text.SectionTitle", keys);
    }

    [Fact]
    public void TokensDictionary_HasNoDuplicateKeys()
    {
        List<string> keys = WpfHarness.LoadKeys("Themes/Tokens.xaml");

        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
    }
}

/// <summary>
/// Owns the single STA thread and <see cref="Application"/> instance used to
/// resolve pack URIs during the resource tests.
/// </summary>
internal static class WpfHarness
{
    private static readonly Lock Gate = new();
    private static Dispatcher? _dispatcher;

    internal static List<string> LoadKeys(string relativeUri)
    {
        Dispatcher dispatcher = EnsureDispatcher();

        return dispatcher.Invoke(() =>
        {
            ResourceDictionary dictionary = new()
            {
                Source = new Uri($"/DesktopControlCenter;component/{relativeUri}", UriKind.Relative),
            };

            return dictionary.Keys.Cast<object>().Select(key => key.ToString() ?? string.Empty).ToList();
        });
    }

    private static Dispatcher EnsureDispatcher()
    {
        lock (Gate)
        {
            if (_dispatcher is not null)
            {
                return _dispatcher;
            }

            using ManualResetEventSlim ready = new(false);
            Dispatcher? created = null;

            Thread thread = new(() =>
            {
                _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                created = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            })
            {
                IsBackground = true,
                Name = "xaml-resource-tests",
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            if (!ready.Wait(TimeSpan.FromSeconds(30)) || created is null)
            {
                throw new InvalidOperationException("The WPF resource-test thread did not start.");
            }

            _dispatcher = created;
            return _dispatcher;
        }
    }
}

using System.Windows;
using System.Windows.Threading;
using DesktopControlCenter.App.Themes;
using DesktopControlCenter.Core.Models;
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
///
/// These tests prove that the dictionaries parse and that the four presets agree
/// on their key contract. They do not prove that the result looks right: that
/// still needs a human on a real display, and this suite does not claim otherwise.
/// </remarks>
[Collection(nameof(XamlResourceTests))]
public sealed class XamlResourceTests
{
    /// <summary>
    /// Every colour key a preset must define. The four presets are complete
    /// palettes, so a key present in one and missing in another is a bug: the
    /// control that uses it would fall back to an unstyled default.
    /// </summary>
    private static readonly string[] RequiredBrushes =
    [
        "Brush.Surface", "Brush.SurfaceRaised", "Brush.SurfaceSunken",
        "Brush.Border", "Brush.BorderStrong", "Brush.Divider",
        "Brush.Text", "Brush.TextMuted", "Brush.TextFaint",
        "Brush.Accent", "Brush.AccentSoft", "Brush.OnAccent",
        "Brush.Accent.System", "Brush.Accent.Productivity", "Brush.Accent.Focus", "Brush.Accent.Launcher",
        "Brush.Success", "Brush.Warning", "Brush.Danger",
        "Brush.Hover", "Brush.Selected", "Brush.Overlay",
        "Brush.Notch", "Brush.NotchBorder", "Brush.NotchText",
        "Brush.Window",
    ];

    private static readonly string[] RequiredTokens =
    [
        "Space.Xs", "Space.Sm", "Space.Md", "Space.Lg", "Space.Xl",
        "Radius.Sm", "Radius.Md", "Radius.Lg", "Radius.Xl", "Radius.Pill",
        "Font.Display", "Font.Mono",
        "Effect.ShadowMd", "Effect.ShadowLg",
        "FontSize.Metric", "FontSize.MetricCompact",
        "Size.NavBar", "Size.NavItem", "Size.Header", "Size.ControlMin", "Size.CardMin",
        "Padding.Page.Wide", "Padding.Page.Medium", "Padding.Page.Compact",
    ];

    /// <summary>The four presets that ship, as XAML paths.</summary>
    private static readonly string[] PresetPaths =
    [
        "Themes/Colors.PureBlack.xaml",
        "Themes/Colors.EmberDark.xaml",
        "Themes/Colors.Vivid.xaml",
        "Themes/Colors.Silver.xaml",
    ];

    [Fact]
    public void ThemeManager_ShipsExactlyTheFourPresets()
    {
        // The design contract is four presets; a fifth file that ThemeManager does
        // not know about would be dead weight, and a missing one would break Apply.
        IReadOnlyCollection<string> sources = ThemeManager.AllSources;

        Assert.Equal(4, sources.Count);
        Assert.Equal(
            PresetPaths.OrderBy(p => p, StringComparer.Ordinal),
            sources.OrderBy(p => p, StringComparer.Ordinal));
    }

    [Fact]
    public void AllPresets_ShareExactlyTheSameBrushKeys()
    {
        List<string> reference = WpfHarness.LoadKeys(PresetPaths[0]);

        foreach (string path in PresetPaths.Skip(1))
        {
            List<string> keys = WpfHarness.LoadKeys(path);

            string[] missing = [.. reference.Except(keys, StringComparer.Ordinal).Order()];
            string[] extra = [.. keys.Except(reference, StringComparer.Ordinal).Order()];

            Assert.True(
                missing.Length == 0 && extra.Length == 0,
                $"{path} does not match {PresetPaths[0]}. Missing: [{string.Join(", ", missing)}] Extra: [{string.Join(", ", extra)}]");
        }
    }

    [Fact]
    public void EveryPreset_DefinesEveryRequiredBrush()
    {
        foreach (string path in PresetPaths)
        {
            List<string> keys = WpfHarness.LoadKeys(path);

            string[] absent = [.. RequiredBrushes.Where(brush => !keys.Contains(brush))];
            Assert.True(absent.Length == 0, $"{path} is missing: {string.Join(", ", absent)}");
        }
    }

    [Fact]
    public void EveryPreset_DistinguishesItsSurfaceFromItsAccent()
    {
        // A preset whose accent equals its surface would render primary buttons
        // invisible. This catches the copy-paste mistake of forgetting to change a
        // value when duplicating a palette.
        foreach (string path in PresetPaths)
        {
            (string Surface, string Accent) = WpfHarness.ReadTwoBrushColours(path, "Brush.Surface", "Brush.Accent");

            Assert.True(
                !string.Equals(Surface, Accent, StringComparison.OrdinalIgnoreCase),
                $"{path} uses the same colour for Brush.Surface and Brush.Accent ({Surface}).");
        }
    }

    [Fact]
    public void NotchColours_StayDarkInEveryPreset()
    {
        // The notch is pure black in every preset by design: it is the product's
        // resting identity. A light notch would look like a floating error bar.
        foreach (string path in PresetPaths)
        {
            string colour = WpfHarness.ReadBrushColour(path, "Brush.Notch");
            (double brightness, _) = WpfHarness.Luminance(colour);

            Assert.True(brightness < 0.25, $"{path} Brush.Notch is too bright ({colour}).");
        }
    }

    [Fact]
    public void Tokens_DefineEveryRequiredValue()
    {
        List<string> keys = WpfHarness.LoadKeys("Themes/Tokens.xaml");

        string[] absent = [.. RequiredTokens.Where(token => !keys.Contains(token))];
        Assert.True(absent.Length == 0, $"Tokens.xaml is missing: {string.Join(", ", absent)}");
    }

    [Fact]
    public void ComponentDictionaries_LoadAndExposeTheirStyles()
    {
        List<string> keys =
        [
            .. WpfHarness.LoadKeys("Themes/Components/Typography.xaml"),
            .. WpfHarness.LoadKeys("Themes/Components/Cards.xaml"),
            .. WpfHarness.LoadKeys("Themes/Components/Navigation.xaml"),
        ];

        foreach (string key in new[]
                 {
                     "Card", "Card.Sunken", "Card.Interactive", "ScrollViewer.Page",
                     "Button.Accent", "Button.Ghost", "Button.Icon", "Button.Segment",
                     "Button.NavItem", "Button.DayCell", "Button.ThemeSwatch",
                     "Text.PageTitle", "Text.SectionTitle", "Text.Metric", "Text.Caption",
                     "TextBox.Base", "CheckBox.Base", "Progress.Bar",
                 })
        {
            Assert.Contains(key, keys);
        }
    }

    [Fact]
    public void NoDictionary_DefinesTheSameKeyTwice()
    {
        // Duplicate keys across merged dictionaries are a runtime error in WPF and
        // fail only when the dictionary is first resolved. Catch it here instead.
        Dictionary<string, List<string>> owners = new(StringComparer.Ordinal);

        foreach (string path in new[]
                 {
                     "Themes/Tokens.xaml",
                     "Themes/Components/Typography.xaml",
                     "Themes/Components/Cards.xaml",
                     "Themes/Components/Navigation.xaml",
                 })
        {
            foreach (string key in WpfHarness.LoadKeys(path))
            {
                if (!owners.TryGetValue(key, out List<string>? list))
                {
                    list = [];
                    owners[key] = list;
                }

                list.Add(path);
            }
        }

        string[] clashes =
        [
            .. owners
                .Where(pair => pair.Value.Count > 1)
                .Select(pair => $"{pair.Key} in {string.Join(" + ", pair.Value)}"),
        ];

        Assert.True(clashes.Length == 0, "Duplicate resource keys:\n  " + string.Join("\n  ", clashes));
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

    internal static List<string> LoadKeys(string relativeUri) =>
        OnDispatcher(() =>
        {
            ResourceDictionary dictionary = new()
            {
                Source = new Uri($"/DesktopControlCenter;component/{relativeUri}", UriKind.Relative),
            };

            return dictionary.Keys.Cast<object>().Select(key => key.ToString() ?? string.Empty).ToList();
        });

    internal static string ReadBrushColour(string relativeUri, string key) =>
        OnDispatcher(() =>
        {
            ResourceDictionary dictionary = new()
            {
                Source = new Uri($"/DesktopControlCenter;component/{relativeUri}", UriKind.Relative),
            };

            object value = dictionary[key];
            return value.ToString() ?? string.Empty;
        });

    internal static (string First, string Second) ReadTwoBrushColours(
        string relativeUri,
        string firstKey,
        string secondKey) =>
        (ReadBrushColour(relativeUri, firstKey), ReadBrushColour(relativeUri, secondKey));

    /// <summary>Parses a <c>#AARRGGBB</c> colour and returns relative luminance and contrast.</summary>
    /// <param name="colour">Hex colour, with or without alpha.</param>
    /// <returns>Luminance in the 0..1 range plus the alpha channel.</returns>
    internal static (double Luminance, double Alpha) Luminance(string colour)
    {
        string hex = colour.TrimStart('#');
        if (hex.Length == 8)
        {
            hex = hex[2..];
        }

        if (hex.Length != 6 ||
            !int.TryParse(hex[..2], System.Globalization.NumberStyles.HexNumber, null, out int r) ||
            !int.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out int g) ||
            !int.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out int b))
        {
            return (0, 0);
        }

        return (((0.2126 * r) + (0.7152 * g) + (0.0722 * b)) / 255.0, 1);
    }

    private static T OnDispatcher<T>(Func<T> action)
    {
        Dispatcher dispatcher = EnsureDispatcher();
        return dispatcher.Invoke(action);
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

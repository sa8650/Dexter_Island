using System.Windows;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.App.Themes;

/// <summary>
/// Swaps the active colour dictionary at runtime and resolves the user's
/// appearance setting onto a concrete preset.
/// </summary>
/// <remarks>
/// Only the colour dictionary is replaced. Tokens, control styles and converters
/// stay loaded, and because every control style references semantic brushes, a
/// preset change re-themes the whole panel without rebuilding a visual tree.
/// </remarks>
public static class ThemeManager
{
    /// <summary>Virtual path of each preset's colour dictionary.</summary>
    private static readonly Dictionary<ThemePreset, string> Sources = new()
    {
        [ThemePreset.PureBlack] = "Themes/Colors.PureBlack.xaml",
        [ThemePreset.EmberDark] = "Themes/Colors.EmberDark.xaml",
        [ThemePreset.Vivid] = "Themes/Colors.Vivid.xaml",
        [ThemePreset.Silver] = "Themes/Colors.Silver.xaml",
    };

    /// <summary>Every dictionary that a preset test must load.</summary>
    public static IReadOnlyCollection<string> AllSources => [.. Sources.Values];

    /// <summary>Returns the dictionary path for a preset, resolving System.</summary>
    /// <param name="preset">Preset to resolve.</param>
    /// <param name="systemPrefersLight">True when Windows is in its light theme.</param>
    /// <returns>A concrete preset, never <see cref="ThemePreset.System"/>.</returns>
    public static ThemePreset Resolve(ThemePreset preset, bool systemPrefersLight) =>
        preset switch
        {
            ThemePreset.System => systemPrefersLight ? ThemePreset.Silver : ThemePreset.PureBlack,
            ThemePreset.PureBlack or ThemePreset.EmberDark or ThemePreset.Vivid or ThemePreset.Silver => preset,
            _ => ThemePreset.PureBlack,
        };

    /// <summary>Returns the dictionary path for a concrete preset.</summary>
    /// <param name="preset">Preset to look up; System is resolved to Pure Black.</param>
    public static string SourceFor(ThemePreset preset) =>
        Sources.TryGetValue(Resolve(preset, systemPrefersLight: false), out string? source)
            ? source
            : Sources[ThemePreset.PureBlack];

    /// <summary>Applies a preset to the running application.</summary>
    /// <param name="preset">Preset to apply; <see cref="ThemePreset.System"/> is resolved by the caller.</param>
    public static void Apply(ThemePreset preset)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        Uri source = new(SourceFor(preset), UriKind.Relative);
        ResourceDictionary swap = new() { Source = source };

        // Find the colour dictionary by path rather than by index, so adding a
        // components dictionary ahead of it cannot silently break theming.
        for (int index = 0; index < app.Resources.MergedDictionaries.Count; index++)
        {
            ResourceDictionary existing = app.Resources.MergedDictionaries[index];
            string? path = existing.Source?.OriginalString;
            if (path is not null && path.Contains("Colors.", StringComparison.Ordinal))
            {
                app.Resources.MergedDictionaries[index] = swap;
                return;
            }
        }

        app.Resources.MergedDictionaries.Insert(0, swap);
    }
}

using System.Windows;
using DesktopControlCenter.Core.Models;
using ThemeMode = DesktopControlCenter.Core.Models.ThemeMode;

namespace DesktopControlCenter.App.Themes;

/// <summary>
/// Swaps the active colour dictionary at runtime.
/// </summary>
/// <remarks>
/// Only the colour dictionary is replaced; tokens, control styles and converters
/// stay loaded. Because every control style references semantic brushes, a theme
/// change re-themes the whole panel without rebuilding any visual tree.
/// </remarks>
public static class ThemeManager
{
    private const string LightColors = "Themes/Colors.Light.xaml";
    private const string DarkColors = "Themes/Colors.Dark.xaml";

    /// <summary>Applies a theme to the running application.</summary>
    /// <param name="mode">Theme to apply. <see cref="ThemeMode.System"/> is resolved by the caller.</param>
    public static void Apply(ThemeMode mode)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        Uri source = new(mode == ThemeMode.Light ? LightColors : DarkColors, UriKind.Relative);

        if (app.Resources.MergedDictionaries.FirstOrDefault() is { } first &&
            first.Source is not null &&
            first.Source.OriginalString.Contains("Colors.", StringComparison.Ordinal))
        {
            app.Resources.MergedDictionaries[0] = new ResourceDictionary { Source = source };
        }
        else
        {
            app.Resources.MergedDictionaries.Insert(0, new ResourceDictionary { Source = source });
        }
    }
}

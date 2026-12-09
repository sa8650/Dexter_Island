namespace DesktopControlCenter.Core.Models;

/// <summary>
/// Visual appearance preset. Each preset is a complete, self-consistent colour
/// scheme; there is no separate light/dark axis.
/// </summary>
/// <remarks>
/// The numeric values are persisted in <c>settings.json</c> and must not be
/// renumbered without a settings migration.
/// </remarks>
public enum ThemePreset
{
    /// <summary>True-black notch with a near-black panel and neutral grey cards (default).</summary>
    PureBlack = 0,

    /// <summary>Black panel with warm amber and orange accents.</summary>
    EmberDark = 1,

    /// <summary>Dark panel with a distinct accent per module.</summary>
    Vivid = 2,

    /// <summary>Light grey shell with white cards and a black notch.</summary>
    Silver = 3,

    /// <summary>Follow the Windows app theme: Pure Black when dark, Silver when light.</summary>
    System = 4,
}

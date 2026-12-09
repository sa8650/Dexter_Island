namespace DesktopControlCenter.Core.Models;

/// <summary>
/// Layout class of the expanded panel, derived purely from its width.
/// </summary>
/// <remarks>
/// Views react to the breakpoint rather than to raw pixel widths so that every
/// screen switches column count and density at the same thresholds. The values
/// are duplicated nowhere: this type is the single source of truth, and the
/// thresholds are asserted by tests.
/// </remarks>
public enum Breakpoint
{
    /// <summary>Narrower than 720 DIP: single-column, reduced padding.</summary>
    Compact = 0,

    /// <summary>720 to 899 DIP: two columns where useful.</summary>
    Medium = 1,

    /// <summary>900 DIP and wider: three columns, two-pane layouts.</summary>
    Wide = 2,
}

/// <summary>Pure layout arithmetic shared by the window, views and tests.</summary>
public static class PanelLayout
{
    /// <summary>Width below which the panel is <see cref="Breakpoint.Compact"/>.</summary>
    public const double CompactUpperBound = 720;

    /// <summary>Width at or above which the panel is <see cref="Breakpoint.Wide"/>.</summary>
    public const double WideLowerBound = 900;

    /// <summary>Smallest expanded width the panel will honour, in DIP.</summary>
    public const double MinPanelWidth = 680;

    /// <summary>Largest expanded width the panel will honour, in DIP.</summary>
    public const double MaxPanelWidth = 1120;

    /// <summary>Smallest expanded height the panel will honour, in DIP.</summary>
    public const double MinPanelHeight = 480;

    /// <summary>Largest expanded height the panel will honour, in DIP.</summary>
    public const double MaxPanelHeight = 900;

    /// <summary>Default expanded width, in DIP.</summary>
    public const double DefaultPanelWidth = 960;

    /// <summary>Default expanded height, in DIP.</summary>
    public const double DefaultPanelHeight = 680;

    /// <summary>Classifies a panel width into a breakpoint.</summary>
    /// <param name="width">Panel width in device-independent pixels.</param>
    /// <returns>The matching breakpoint.</returns>
    public static Breakpoint ForWidth(double width)
    {
        if (width < CompactUpperBound)
        {
            return Breakpoint.Compact;
        }

        return width < WideLowerBound ? Breakpoint.Medium : Breakpoint.Wide;
    }

    /// <summary>
    /// Clamps a requested panel size into the supported range and inside the
    /// visible work area, so a small display can never produce an oversized panel.
    /// </summary>
    /// <param name="requestedWidth">Width the user asked for.</param>
    /// <param name="requestedHeight">Height the user asked for.</param>
    /// <param name="workAreaWidth">Width of the target monitor's work area.</param>
    /// <param name="workAreaHeight">Height of the target monitor's work area.</param>
    /// <returns>
    /// A width and height that fits the work area. When the work area is smaller
    /// than the minimum panel size the work area itself wins, because fitting on
    /// screen matters more than the nominal minimum.
    /// </returns>
    public static (double Width, double Height) ClampSize(
        double requestedWidth,
        double requestedHeight,
        double workAreaWidth,
        double workAreaHeight)
    {
        double width = Clamp(requestedWidth, MinPanelWidth, MaxPanelWidth);
        double height = Clamp(requestedHeight, MinPanelHeight, MaxPanelHeight);

        // Reserve the outer margin used by the window so the panel never touches
        // the taskbar or the screen edge.
        double usableWidth = Math.Max(1, workAreaWidth - (2 * WindowMargin));
        double usableHeight = Math.Max(1, workAreaHeight - (2 * WindowMargin));

        return (Math.Min(width, usableWidth), Math.Min(height, usableHeight));
    }

    /// <summary>Outer margin between the panel and the screen edge, in DIP.</summary>
    public const double WindowMargin = 10;

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return Math.Min(Math.Max(value, min), max);
    }
}

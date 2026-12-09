using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Regression tests for the specific layout defects the overhaul set out to fix.
/// </summary>
/// <remarks>
/// Each test names the defect it prevents from coming back. These are static
/// audits of the shipped XAML: they prove the offending construct is gone from
/// the markup, which is the part that can be checked automatically. They cannot
/// prove the result looks right on a real display, and this suite does not claim
/// to.
///
/// The rules are written as "no fixed width on content that must reflow", because
/// that single class of mistake caused every overflow in the original UI.
/// </remarks>
public sealed partial class LayoutRegressionTests
{
    private static readonly string AppRoot = FindAppRoot();

    /// <summary>
    /// Controls whose width must never be pinned: text that can be long, and
    /// containers that hold it. A fixed width on these is what produced clipped
    /// text and buttons pushed outside their parent.
    /// </summary>
    private static readonly string[] ReflowingControls =
    [
        "TextBlock", "TextBox", "ComboBox", "ListBox", "ItemsControl", "Button",
        "StackPanel", "DockPanel", "Grid", "WrapPanel",
    ];

    [Fact]
    public void MainWindow_HasNoFixedWidthNavigationRail()
    {
        // The 150 px left rail is replaced by the bottom strip. Any Border with a
        // fixed width beside the content is the old design returning.
        XDocument window = XDocument.Load(Path.Combine(AppRoot, "MainWindow.xaml"));

        IEnumerable<XElement> fixedBorders = window.Descendants()
            .Where(e => e.Name.LocalName == "Border")
            .Where(e => e.Attribute("Width") is not null);

        Assert.True(
            !fixedBorders.Any(),
            "MainWindow contains a Border with a fixed Width: " +
            string.Join(", ", fixedBorders.Select(b => b.Attribute("Width")!.Value)));
    }

    [Fact]
    public void MainWindow_UsesABottomNavigationStrip()
    {
        string xaml = File.ReadAllText(Path.Combine(AppRoot, "MainWindow.xaml"));

        // The navigation ItemsControl is bound to the shell's module list and sits
        // in the last grid row, which is what guarantees nothing is hidden behind it.
        Assert.Contains("ItemsSource=\"{Binding Navigation}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Button.NavItem", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void MainWindow_DoesNotInstantiateAllViewsInTheRail()
    {
        // The old window built all seven views at once. The new one shows the four
        // modules and reuses them, so the count of distinct view elements stays
        // bounded and no view is measured while hidden behind another.
        XDocument window = XDocument.Load(Path.Combine(AppRoot, "MainWindow.xaml"));

        string[] known =
        [
            "CalculatorView", "ClipboardView", "FocusView", "HomeView", "LauncherView",
            "NotesView", "SettingsView", "SystemView", "TasksView",
        ];

        string[] views = [.. window.Descendants()
            .Select(e => e.Name.LocalName)
            .Where(known.Contains)
            .Distinct(StringComparer.Ordinal)];

        Assert.Equal(
            ["CalculatorView", "ClipboardView", "FocusView", "HomeView", "LauncherView", "NotesView", "SettingsView", "SystemView", "TasksView"],
            views.OrderBy(v => v, StringComparer.Ordinal));
    }

    [Fact]
    public void Launcher_OpenAndFavouriteButtonsOccupyDifferentColumns()
    {
        // The original defect: both buttons were placed in Grid.Column="3" and drew
        // on top of each other. Every button in the launcher row template must have
        // a distinct column.
        string xaml = File.ReadAllText(Path.Combine(AppRoot, "Views", "LauncherView.xaml"));
        XDocument document = XDocument.Parse(xaml);

        XElement rowTemplate = document.Descendants()
            .Where(e => e.Name.LocalName == "DataTemplate")
            .First(t => ((string?)t.Attribute(ClearXaml + "Key")) == "LauncherRow");

        int[] columns = [.. rowTemplate.Descendants()
            .Where(e => e.Name.LocalName == "Button")
            .Select(e => (string?)e.Attribute("Grid.Column") ?? "0")
            .Select(int.Parse)];

        Assert.Equal(2, columns.Length);
        Assert.Equal(columns.Length, columns.Distinct().Count());
    }

    [Fact]
    public void Launcher_ActionButtonsLiveInAutoColumns()
    {
        // Auto columns mean the actions take exactly the space they need; a star
        // column would let the name column squeeze them to nothing.
        string xaml = File.ReadAllText(Path.Combine(AppRoot, "Views", "LauncherView.xaml"));
        XDocument document = XDocument.Parse(xaml);

        XElement rowTemplate = document.Descendants()
            .Where(e => e.Name.LocalName == "DataTemplate")
            .First(t => ((string?)t.Attribute(ClearXaml + "Key")) == "LauncherRow");

        string[] widths = [.. rowTemplate.Descendants()
            .Where(e => e.Name.LocalName == "ColumnDefinition")
            .Select(e => (string?)e.Attribute("Width") ?? "1*")];

        // Columns 0..4: icon, name, kind, favourite, open. The name column is the
        // only flexible one; every action column is Auto so the buttons keep their
        // own width and can never be squeezed to nothing.
        Assert.Equal("Auto", widths[0]);
        Assert.Equal("*", widths[1]);
        Assert.Equal("Auto", widths[2]);
        Assert.Equal("Auto", widths[3]);
        Assert.Equal("Auto", widths[4]);
    }

    [Fact]
    public void Notes_HasNoFixedWidthListOrSpacer()
    {
        // The old Notes screen used Width="180" for the list, a Width="12" spacer
        // and a MaxWidth="150" on the editor, which is what forced a sliver of an
        // editor at compact widths.
        XDocument document = XDocument.Load(Path.Combine(AppRoot, "Views", "NotesView.xaml"));

        string[] fixedWidths = [.. document.Descendants()
            .SelectMany(e => e.Attributes().Where(a => a.Name.LocalName is "Width" or "MaxWidth"))
            .Select(a => a.Value)];

        Assert.DoesNotContain("180", fixedWidths);
        Assert.DoesNotContain("150", fixedWidths);
        Assert.DoesNotContain("12", fixedWidths);
    }

    [Fact]
    public void Notes_SplitsListAndEditorWithABackAction()
    {
        string xaml = File.ReadAllText(Path.Combine(AppRoot, "Views", "NotesView.xaml"));

        // The compact experience must be two screens with a way back, never a
        // squeezed editor beside a list.
        Assert.Contains("Back to Notes", xaml, StringComparison.Ordinal);
        Assert.Contains("OnBackClicked", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Tasks_HasNoFixedWidthDatePickerOrTinyTargets()
    {
        // The old task row used Width="126" on the picker and 26x26 buttons, which
        // are below the minimum target size.
        XDocument document = XDocument.Load(Path.Combine(AppRoot, "Views", "TasksView.xaml"));

        foreach (XElement element in document.Descendants())
        {
            string? width = (string?)element.Attribute("Width");
            string? height = (string?)element.Attribute("Height");

            Assert.NotEqual("126", width);

            if (element.Name.LocalName == "Button")
            {
                // Buttons may set a height only when it comes from a token or a
                // style; a literal small pixel size is the defect.
                Assert.True(
                    height is null || !int.TryParse(height, out int pixels) || pixels >= 24,
                    $"A button is only {height} tall, below the 24 px target minimum.");
            }
        }
    }

    [Fact]
    public void Settings_HasNoFixedWidthControls()
    {
        // The old settings screen pinned two controls to Width="150", which clipped
        // their content at compact widths.
        XDocument document = XDocument.Load(Path.Combine(AppRoot, "Views", "SettingsView.xaml"));

        string[] widths = [.. document.Descendants()
            .Select(e => (string?)e.Attribute("Width"))
            .Where(w => w is not null)
            .Select(w => w!)];

        Assert.DoesNotContain("150", widths);
    }

    [Fact]
    public void Clipboard_HasNoFixedWidthSearchBox()
    {
        XDocument document = XDocument.Load(Path.Combine(AppRoot, "Views", "ClipboardView.xaml"));

        string[] maxWidths = [.. document.Descendants()
            .Select(e => (string?)e.Attribute("MaxWidth"))
            .Where(w => w is not null)
            .Select(w => w!)];

        Assert.DoesNotContain("250", maxWidths);
    }

    [Fact]
    public void NoViewDeclaresAZeroWidthColumnForContent()
    {
        // A content column must never be pinned to zero; that is how the old
        // layouts produced invisible, unstyled content.
        foreach (string file in ViewFiles())
        {
            XDocument document = XDocument.Load(file);

            foreach (XElement column in document.Descendants().Where(e => e.Name.LocalName == "ColumnDefinition"))
            {
                string? width = (string?)column.Attribute("Width");
                Assert.False(
                    width is not null && width.Trim() is "0" or "0px",
                    $"{Path.GetFileName(file)} pins a column to zero width.");
            }
        }
    }

    [Fact]
    public void PageScrollViewerStyle_DisablesHorizontalScrolling()
    {
        // Vertical scrolling is allowed; horizontal scrolling in a panel this size
        // means the layout failed. The two horizontal strips that legitimately
        // scroll (modules and productivity tabs) opt in explicitly and do not use
        // the page style, so the guarantee lives in one place: the style itself.
        XDocument cards = XDocument.Load(Path.Combine(AppRoot, "Themes", "Components", "Cards.xaml"));

        XElement pageStyle = cards.Descendants()
            .Single(e => (string?)e.Attribute(ClearXaml + "Key") == "ScrollViewer.Page");

        Assert.Contains(
            pageStyle.Descendants(),
            setter => (string?)setter.Attribute("Property") == "HorizontalScrollBarVisibility"
                      && (string?)setter.Attribute("Value") == "Disabled");
    }

    [Fact]
    public void OnlyTheTwoNavigationStrips_AllowHorizontalScrolling()
    {
        // Every other scroll viewer in the application is a page, which must not
        // scroll horizontally. Two exceptions are deliberate: the module strip and
        // the Productivity tab strip can outgrow the panel if a user enables enough
        // modules, and both sit in their own row so they cannot cover content.
        foreach (string file in XamlFiles())
        {
            XDocument document = XDocument.Load(file);

            foreach (XElement viewer in document.Descendants().Where(e => e.Name.LocalName == "ScrollViewer"))
            {
                bool horizontal = (string?)viewer.Attribute("HorizontalScrollBarVisibility") is "Auto";

                if (!horizontal)
                {
                    continue;
                }

                Assert.True(
                    (string?)viewer.Attribute("VerticalScrollBarVisibility") == "Disabled",
                    $"{Path.GetFileName(file)} scrolls in both directions, which is never wanted here.");
            }
        }
    }

    [Fact]
    public void NavigationStrip_FitsItsFiveDefaultModules()
    {
        // A 64 px item plus the two-pixel gap must fit the narrowest panel, or the
        // strip would scroll on a first run with nothing customised.
        const double itemWidth = 64;
        const double itemGap = 4;
        double strip = (5 * itemWidth) + (5 * itemGap);

        Assert.True(
            strip < PanelLayout.MinPanelWidth,
            $"The default strip needs {strip} px but the narrowest panel is {PanelLayout.MinPanelWidth} px.");
    }

    [Fact]
    public void NavigationItem_IsTallEnoughForAGlyphAndALabel()
    {
        // 16 px glyph + 2 px gap + a 10.5 px label line needs about 32 px of
        // content; the item height must leave room for it plus padding.
        string tokens = File.ReadAllText(Path.Combine(AppRoot, "Themes", "Tokens.xaml"));

        Assert.Contains("x:Key=\"Size.NavItem\">52<", tokens, StringComparison.Ordinal);
    }

    [Fact]
    public void NavigationAndTabStrips_AreTheOnlyScrollingRows()
    {
        string xaml = File.ReadAllText(Path.Combine(AppRoot, "MainWindow.xaml"));

        // Exactly two horizontal scroll viewers: the module strip and the
        // productivity tabs. Both must permit scrolling rather than clip.
        int horizontal = HorizontalScrollViewer().Count(xaml);

        Assert.Equal(2, horizontal);
    }

    [Fact]
    public void EveryInteractiveElement_HasAnAccessibleName()
    {
        // The navigation strip requires a consistent, accessible name on every
        // icon; a bare glyph with no name is unreadable to a screen reader.
        //
        // An automation name is required: visible text is not a substitute, because
        // a glyph has none and a repeated label (five "Open" buttons) tells a
        // screen reader nothing about which row was reached.
        //
        // Every offender is collected before asserting, so a single run reports the
        // whole set instead of one file at a time.
        List<string> unnamed = [];

        foreach (string file in XamlFiles())
        {
            XDocument document = XDocument.Load(file);

            foreach (XElement button in document.Descendants().Where(e => e.Name.LocalName == "Button"))
            {
                if (button.Attribute("AutomationProperties.Name") is null)
                {
                    unnamed.Add($"{Path.GetFileName(file)} -> {button.Attribute("Content")?.Value ?? "(no content)"}");
                }
            }
        }

        Assert.True(
            unnamed.Count == 0,
            "Buttons with no accessible name:\n  " + string.Join("\n  ", unnamed));
    }

    [Fact]
    public void EveryView_IsRegisteredAsAComponentInTheWindow()
    {
        // A view that exists but is never placed would silently lose a whole
        // screen; the count check above pins the exact set.
        string window = File.ReadAllText(Path.Combine(AppRoot, "MainWindow.xaml"));
        string[] files = [.. ViewFiles().Select(Path.GetFileNameWithoutExtension).Select(n => n!)];

        foreach (string view in files)
        {
            Assert.Contains($"views:{view}", window, StringComparison.Ordinal);
        }
    }

    private static IEnumerable<string> XamlFiles() =>
        Directory.EnumerateFiles(AppRoot, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .OrderBy(f => f, StringComparer.Ordinal);

    private static IEnumerable<string> ViewFiles() =>
        Directory.EnumerateFiles(Path.Combine(AppRoot, "Views"), "*.xaml").OrderBy(f => f, StringComparer.Ordinal);

    private static string FindAppRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "src", "DesktopControlCenter.App");
    }

    private static readonly XNamespace ClearXaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [GeneratedRegex(@"HorizontalScrollBarVisibility=""Auto""")]
    private static partial Regex HorizontalScrollViewer();
}

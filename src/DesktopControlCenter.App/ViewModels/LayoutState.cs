using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.App.ViewModels;

/// <summary>
/// The panel's current width class, exposed to every view so responsive layout
/// is data-driven rather than baked into separate copies of each screen.
/// </summary>
/// <remarks>
/// Views bind to <see cref="Breakpoint"/> through <c>BreakpointEquals</c> and
/// <c>BreakpointAtLeast</c> converters. The arithmetic itself lives in
/// <see cref="PanelLayout"/> so it can be tested without a window.
/// </remarks>
public sealed partial class LayoutState : ObservableObject
{
    private double _width = PanelLayout.DefaultPanelWidth;
    private Breakpoint _breakpoint = Breakpoint.Wide;

    /// <summary>Current panel width in device-independent pixels.</summary>
    public double Width
    {
        get => _width;
        private set
        {
            if (SetProperty(ref _width, value))
            {
                Breakpoint = PanelLayout.ForWidth(value);
                OnPropertyChanged(nameof(IsCompact));
                OnPropertyChanged(nameof(IsMedium));
                OnPropertyChanged(nameof(IsWide));
                OnPropertyChanged(nameof(PagePadding));
                OnPropertyChanged(nameof(CardPadding));
                OnPropertyChanged(nameof(ColumnCount));
            }
        }
    }

    /// <summary>Width class derived from <see cref="Width"/>.</summary>
    public Breakpoint Breakpoint
    {
        get => _breakpoint;
        private set => SetProperty(ref _breakpoint, value);
    }

    /// <summary>True when narrower than 720 DIP.</summary>
    public bool IsCompact => Breakpoint == Breakpoint.Compact;

    /// <summary>True between 720 and 899 DIP.</summary>
    public bool IsMedium => Breakpoint == Breakpoint.Medium;

    /// <summary>True at 900 DIP and above.</summary>
    public bool IsWide => Breakpoint == Breakpoint.Wide;

    /// <summary>Number of dashboard columns appropriate to the width.</summary>
    public int ColumnCount => Breakpoint switch
    {
        Breakpoint.Compact => 1,
        Breakpoint.Medium => 2,
        _ => 3,
    };

    /// <summary>Page padding appropriate to the width.</summary>
    public Thickness PagePadding => Breakpoint switch
    {
        Breakpoint.Compact => new Thickness(12, 10, 12, 10),
        Breakpoint.Medium => new Thickness(16, 14, 16, 14),
        _ => new Thickness(20, 18, 20, 18),
    };

    /// <summary>Card padding appropriate to the width.</summary>
    public Thickness CardPadding => Breakpoint == Breakpoint.Compact
        ? new Thickness(12)
        : new Thickness(16);

    /// <summary>Updates the width; called by the window when it resizes.</summary>
    /// <param name="width">New panel width.</param>
    public void Update(double width)
    {
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
        {
            return;
        }

        Width = width;
    }
}

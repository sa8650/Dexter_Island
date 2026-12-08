using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DesktopControlCenter.App.ViewModels.Destinations;

namespace DesktopControlCenter.App.Views;

/// <summary>Application launcher.</summary>
public partial class LauncherView : UserControl
{
    /// <summary>Creates the view.</summary>
    public LauncherView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => FocusSearchBox();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is LauncherViewModel previous)
        {
            previous.FocusSearchRequested -= OnFocusSearchRequested;
        }

        if (e.NewValue is LauncherViewModel current)
        {
            current.FocusSearchRequested += OnFocusSearchRequested;
        }
    }

    private void OnFocusSearchRequested(object? sender, EventArgs e) => FocusSearchBox();

    private void FocusSearchBox() => Dispatcher.BeginInvoke(
        DispatcherPriority.Input,
        new Action(() =>
        {
            SearchBox.Focus();
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }));
}

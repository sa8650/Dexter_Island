using System.Windows;
using System.Windows.Controls;
using DesktopControlCenter.App.ViewModels.Destinations;

namespace DesktopControlCenter.App.Views;

/// <summary>System overview dashboard.</summary>
public partial class OverviewView : UserControl
{
    /// <summary>Creates the view.</summary>
    public OverviewView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is OverviewViewModel previous)
        {
            previous.HistoryUpdated -= OnHistoryUpdated;
        }

        if (e.NewValue is OverviewViewModel current)
        {
            current.HistoryUpdated += OnHistoryUpdated;
        }
    }

    private void OnHistoryUpdated(object? sender, IReadOnlyList<double> history) =>
        Dispatcher.BeginInvoke(() => CpuGraph.Values = history);
}

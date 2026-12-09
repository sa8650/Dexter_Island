using System.Windows;
using System.Windows.Controls;
using DesktopControlCenter.App.ViewModels.Destinations;

namespace DesktopControlCenter.App.Views;

/// <summary>
/// Notes list and editor.
/// </summary>
/// <remarks>
/// This code-behind exists for one reason: the list/editor split cannot be
/// expressed in XAML. Which panes are visible depends on both the panel width
/// (a window measurement) and whether a note is open (view-model state), and the
/// result has to change the grid's column definitions as well as visibility.
///
/// No note data is read or written here: everything goes through
/// <see cref="NotesViewModel"/>.
/// </remarks>
public partial class NotesView : UserControl
{
    /// <summary>Width below which the list and editor become separate screens.</summary>
    private const double SplitWidth = 900;

    private NotesViewModel? _viewModel;

    /// <summary>Creates the view.</summary>
    public NotesView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => UpdateLayoutMode();
        SizeChanged += (_, _) => UpdateLayoutMode();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as NotesViewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateLayoutMode();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NotesViewModel.HasSelection)
            or nameof(NotesViewModel.IsCompactListVisible)
            or nameof(NotesViewModel.SelectedNote))
        {
            UpdateLayoutMode();
        }
    }

    /// <summary>Applies the pane arrangement for the current width and selection.</summary>
    private void UpdateLayoutMode()
    {
        if (_viewModel is null)
        {
            return;
        }

        bool wide = ActualWidth >= SplitWidth;
        bool showEditor = wide || !_viewModel.IsCompactListVisible;

        ListPanel.Visibility = showEditor && !wide ? Visibility.Collapsed : Visibility.Visible;
        EditorPanel.Visibility = showEditor ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;

        if (wide)
        {
            // Two equal star columns so neither pane can collapse the other.
            ListColumn.Width = new GridLength(1, GridUnitType.Star);
            GutterColumn.Width = new GridLength(10);
            EditorColumn.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(EditorPanel, 2);
            Grid.SetColumnSpan(ListPanel, 1);
            Grid.SetColumnSpan(EditorPanel, 1);
        }
        else
        {
            // A single full-width pane at a time. Both panes span every column so
            // whichever is visible always fills the view.
            ListColumn.Width = new GridLength(1, GridUnitType.Star);
            GutterColumn.Width = new GridLength(0);
            EditorColumn.Width = new GridLength(0);
            Grid.SetColumn(ListPanel, 0);
            Grid.SetColumn(EditorPanel, 0);
            Grid.SetColumnSpan(ListPanel, 3);
            Grid.SetColumnSpan(EditorPanel, 3);
        }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _ = _viewModel.ShowListAsync();
        }
    }
}

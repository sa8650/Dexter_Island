using System.Windows.Controls;
using DesktopControlCenter.App.ViewModels.Destinations;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.App.Views;

/// <summary>Quick notes with a list and editor.</summary>
public partial class NotesView : UserControl
{
    /// <summary>Creates the view.</summary>
    public NotesView() => InitializeComponent();

    private void OnNoteSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is NotesViewModel viewModel &&
            sender is ListBox { SelectedItem: Note note })
        {
            viewModel.OpenNoteCommand.Execute(note);
        }
    }
}

using System.Windows;
using System.Windows.Media;

namespace DesktopControlCenter.App;

/// <summary>
/// Placeholder shell window used while the floating panel is being assembled.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Creates the window and positions it in the top centre of the primary screen.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Rect workArea = SystemParameters.WorkArea;
        Left = workArea.Left + ((workArea.Width - ActualWidth) / 2);
        Top = workArea.Top;
    }
}

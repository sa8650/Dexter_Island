using System.Windows.Controls;
using System.Windows.Input;
using DesktopControlCenter.App.ViewModels.Destinations;

namespace DesktopControlCenter.App.Views;

/// <summary>Pomodoro timer and calculator.</summary>
public partial class ToolsView : UserControl
{
    /// <summary>Creates the view.</summary>
    public ToolsView()
    {
        InitializeComponent();
        Focusable = true;
        KeyDown += OnKeyDown;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not ToolsViewModel viewModel)
        {
            return;
        }

        // Keyboard support mirrors the on-screen keypad, but only while the
        // calculator area owns focus so text entry is never intercepted.
        if (e.Key is >= Key.D0 and <= Key.D9)
        {
            viewModel.CalculatorDigitCommand.Execute(((int)e.Key - (int)Key.D0).ToString());
            e.Handled = true;
            return;
        }

        if (e.Key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            viewModel.CalculatorDigitCommand.Execute(((int)e.Key - (int)Key.NumPad0).ToString());
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Add:
                viewModel.CalculatorOperatorCommand.Execute("add");
                e.Handled = true;
                break;
            case Key.Subtract:
                viewModel.CalculatorOperatorCommand.Execute("subtract");
                e.Handled = true;
                break;
            case Key.Multiply:
                viewModel.CalculatorOperatorCommand.Execute("multiply");
                e.Handled = true;
                break;
            case Key.Divide:
                viewModel.CalculatorOperatorCommand.Execute("divide");
                e.Handled = true;
                break;
            case Key.Enter:
                viewModel.CalculatorEqualsCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Back:
                viewModel.CalculatorBackspaceCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                viewModel.CalculatorClearCommand.Execute(null);
                e.Handled = true;
                break;
            default:
                break;
        }
    }
}

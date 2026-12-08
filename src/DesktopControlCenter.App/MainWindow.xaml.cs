using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DesktopControlCenter.App.Themes;
using DesktopControlCenter.App.ViewModels;
using DesktopControlCenter.App.Views;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Infrastructure.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App;

/// <summary>
/// The floating control centre: a collapsed pill that expands into the full
/// panel.
/// </summary>
/// <remarks>
/// Code-behind here is limited to window chrome concerns that cannot be
/// expressed in a view model: DPI-aware placement, the expand/collapse
/// animation, the tray icon, drag handling and shutdown. Every feature action
/// is a bound command on <see cref="ShellViewModel"/>.
/// </remarks>
public partial class MainWindow : Window, ITrayIconHandle
{
    private const double PillWidth = 440;
    private const double PillHeight = 76;
    private const double WindowMargin = 10;

    private readonly ShellViewModel _viewModel;
    private readonly IWindowPlacementService _placement;
    private readonly ISingleInstanceGuard _instanceGuard;
    private readonly IHotkeyService _hotkeys;
    private readonly ILogger<MainWindow> _logger;
    private bool _allowClose;
    private bool _isAnimating;
    private Point _dragStart;
    private bool _isDragging;

    /// <summary>Creates the window from the application service provider.</summary>
    public MainWindow()
    {
        InitializeComponent();

        IServiceProvider services = App.Services;
        _viewModel = services.GetRequiredService<ShellViewModel>();
        _placement = services.GetRequiredService<IWindowPlacementService>();
        _instanceGuard = services.GetRequiredService<ISingleInstanceGuard>();
        _hotkeys = services.GetRequiredService<IHotkeyService>();
        _logger = services.GetRequiredService<ILogger<MainWindow>>();

        DataContext = _viewModel;
        TrayIcon.IconSource = new System.Windows.Media.Imaging.BitmapImage(
            new Uri("pack://application:,,,/Resources/app.ico"));

        WireEvents();
    }

    /// <inheritdoc />
    public void ShowBalloon(string title, string message, bool isWarning)
    {
        // The tray balloon is the only local notification channel available
        // without registering a Windows app identity. The severity is reflected
        // in the title so the call stays on the library's stable surface.
        string prefix = isWarning ? "Warning: " : string.Empty;
        TrayIcon.ShowNotification(prefix + title, message);
    }

    /// <summary>Expands the panel and brings it to the foreground.</summary>
    public void ExpandPanel() => _ = _viewModel.ExpandAsync();

    /// <summary>Collapses the panel back to the pill.</summary>
    public void CollapsePanel() => _viewModel.Collapse();

    /// <summary>Toggles between the two states; used by the global shortcut.</summary>
    public void TogglePanel() => _ = _viewModel.ToggleAsync();

    /// <summary>Reveals the window and navigates to a destination.</summary>
    /// <param name="destination">Destination to show.</param>
    public void RevealDestination(ShellDestination destination)
    {
        ShowFromTray();
        Dispatcher.Invoke(() => _ = _viewModel.NavigateAsync(destination));
    }

    /// <summary>Shows the window again after it was hidden to the tray.</summary>
    public void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        ApplyPlacement();
        Activate();
    }

    private void WireEvents()
    {
        _viewModel.ExpandRequested += (_, _) => AnimateTo(expanded: true);
        _viewModel.CollapseRequested += (_, _) => AnimateTo(expanded: false);
        _viewModel.HideRequested += (_, _) => HideToTray();
        _viewModel.ExitRequested += (_, _) => RequestExit();
        _viewModel.ThemeChanged += (_, theme) => ThemeManager.Apply(theme);

        _hotkeys.HotkeyPressed += OnHotkeyPressed;
        _instanceGuard.SecondInstanceAttempted += OnSecondInstanceAttempted;

        Loaded += OnLoaded;
        Closing += OnClosing;
        Deactivated += OnDeactivated;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPlacement();
        _viewModel.Initialize();
        _instanceGuard.StartListening();
        RegisterHotkey();
        _logger.LogInformation("The floating panel is ready.");
    }

    private void RegisterHotkey()
    {
        Core.Common.OperationResult<bool> result = _hotkeys.Register(_viewModel.HotkeyHint);
        if (!result.IsSuccess)
        {
            // A conflicting shortcut must be reported, not silently ignored.
            _viewModel.ReportStatus(result.Error);
            _logger.LogWarning("The global shortcut could not be registered.");
        }
    }

    private void ApplyPlacement()
    {
        PanelSettings panel = _viewModel.IsExpanded
            ? new PanelSettings
            {
                PanelWidth = _viewModel.PanelWidth,
                PanelHeight = _viewModel.PanelHeight,
                Anchor = PanelAnchor.TopCenter,
            }
            : new PanelSettings();

        (double width, double height) = CurrentSize();
        (double left, double top) = _placement.GetPosition(
            width, height, _viewModel.IsExpanded ? PanelAnchor.TopCenter : panel.Anchor,
            panel.MonitorIndex, WindowMargin);

        (double, double)? clamped = _placement.ClampToVisibleScreen(left, top, width, height);
        (double finalLeft, double finalTop) = clamped ?? (left, top);

        Left = finalLeft;
        Top = finalTop;
    }

    private (double Width, double Height) CurrentSize() =>
        _viewModel.IsExpanded
            ? (_viewModel.PanelWidth + 20, _viewModel.PanelHeight + 20)
            : (PillWidth, PillHeight);

    private void AnimateTo(bool expanded)
    {
        if (_isAnimating)
        {
            return;
        }

        int durationMs = _viewModel.AnimationDurationMs;
        if (durationMs <= 0)
        {
            ApplySize(expanded);
            ApplyPlacement();
            return;
        }

        _isAnimating = true;

        DoubleAnimation widthAnimation = new(
            expanded ? _viewModel.PanelWidth + 20 : PillWidth,
            TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

        DoubleAnimation heightAnimation = new(
            expanded ? _viewModel.PanelHeight + 20 : PillHeight,
            TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

        DoubleAnimation scaleAnimation = new(expanded ? 1 : 0.96, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

        widthAnimation.Completed += (_, _) =>
        {
            _isAnimating = false;
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            ApplySize(expanded);
            ApplyPlacement();
        };

        BeginAnimation(WidthProperty, widthAnimation);
        BeginAnimation(HeightProperty, heightAnimation);
        PanelScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimation);
        ApplyPlacement();
    }

    private void ApplySize(bool expanded)
    {
        Width = expanded ? _viewModel.PanelWidth + 20 : PillWidth;
        Height = expanded ? _viewModel.PanelHeight + 20 : PillHeight;
    }

    private void OnHotkeyPressed(object? sender, EventArgs e) =>
        Dispatcher.Invoke(TogglePanel);

    private void OnSecondInstanceAttempted(object? sender, EventArgs e) =>
        Dispatcher.Invoke(ShowFromTray);

    private void HideToTray()
    {
        Hide();
        TrayIcon.ToolTipText = "Desktop Control Center — still running";
    }

    private void RequestExit()
    {
        _allowClose = true;
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        // Closing the window must not terminate the application; the tray icon is
        // the persistent surface. This mirrors how the user expects a floating
        // utility to behave.
        e.Cancel = true;
        HideToTray();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        // Do not steal focus back; only ensure a collapsed pill stays visible.
        if (_viewModel.IsCollapsed && !IsVisible)
        {
            Show();
        }
    }

    private void OnPillClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _ = _viewModel.ExpandAsync();
        e.Handled = true;
    }

    private void OnHeaderDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ClickCount > 1)
        {
            return;
        }

        _isDragging = true;
        _dragStart = e.GetPosition(this);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (!_isDragging)
        {
            return;
        }

        Point current = e.GetPosition(this);
        double deltaX = current.X - _dragStart.X;
        double deltaY = current.Y - _dragStart.Y;

        if (Math.Abs(deltaX) < 2 && Math.Abs(deltaY) < 2)
        {
            return;
        }

        _isDragging = false;

        (double left, double top)? clamped = _placement.ClampToVisibleScreen(
            Left + deltaX, Top + deltaY, ActualWidth, ActualHeight);

        if (clamped is { } position)
        {
            Left = position.left;
            Top = position.top;
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _isDragging = false;
    }

    /// <inheritdoc />
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Key == Key.Escape && _viewModel.IsExpanded)
        {
            _viewModel.Collapse();
            e.Handled = true;
        }
    }

    private void OnTrayIconClicked(object sender, RoutedEventArgs e) => TogglePanel();

    private void OnTrayOpenClicked(object sender, RoutedEventArgs e) => ShowFromTray();

    private void OnTrayLauncherClicked(object sender, RoutedEventArgs e) =>
        RevealDestination(ShellDestination.Launcher);

    private void OnTraySettingsClicked(object sender, RoutedEventArgs e) =>
        RevealDestination(ShellDestination.Settings);

    private void OnTrayExitClicked(object sender, RoutedEventArgs e) => RequestExit();
}

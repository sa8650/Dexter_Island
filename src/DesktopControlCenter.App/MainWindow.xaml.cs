using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DesktopControlCenter.App.Themes;
using DesktopControlCenter.App.ViewModels;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Infrastructure.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App;

/// <summary>
/// The floating control centre: a compact notch that expands into the full panel.
/// </summary>
/// <remarks>
/// Code-behind here is limited to window chrome that no view model can own:
/// DPI-aware placement, the expand/collapse animation, the notch drag, the tray
/// icon and shutdown. Every feature action is a bound command on
/// <see cref="ShellViewModel"/>.
///
/// Both visual states live in the one window and the window resizes between them;
/// the notch is not a second window. That is what keeps a single taskbar entry, a
/// single tray icon and one place where placement is computed.
/// </remarks>
public partial class MainWindow : Window, ITrayIconHandle
{
    /// <summary>Width of the collapsed notch, in device-independent pixels.</summary>
    private const double NotchWidth = 420;

    /// <summary>Height of the collapsed notch.</summary>
    private const double NotchHeight = 44;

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
        PanelHost.SizeChanged += OnPanelSizeChanged;
        TrayIcon.IconSource = new System.Windows.Media.Imaging.BitmapImage(
            new Uri("pack://application:,,,/Resources/app.ico"));

        WireEvents();
    }

    /// <inheritdoc />
    public void ShowBalloon(string title, string message, bool isWarning)
    {
        // The tray balloon is the only local notification channel available
        // without registering a Windows app identity. Severity is reflected in the
        // title so the call stays on the library's stable surface.
        string prefix = isWarning ? "Warning: " : string.Empty;
        TrayIcon.ShowNotification(prefix + title, message);
    }

    /// <summary>Expands the panel and brings it to the foreground.</summary>
    public void ExpandPanel() => _ = _viewModel.ExpandAsync();

    /// <summary>Collapses the panel back to the notch.</summary>
    public void CollapsePanel() => _viewModel.Collapse();

    /// <summary>Toggles between the two states; used by the global shortcut.</summary>
    public void TogglePanel() => _ = _viewModel.ToggleAsync();

    /// <summary>Reveals the window and navigates to a module.</summary>
    /// <param name="module">Module to show.</param>
    public void RevealModule(ShellModule module)
    {
        ShowFromTray();
        Dispatcher.Invoke(() => _ = _viewModel.NavigateAsync(module));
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

        ApplySize(_viewModel.IsExpanded);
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
        ApplySize(_viewModel.IsExpanded);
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

    /// <summary>
    /// Places the window for its current state.
    /// </summary>
    /// <remarks>
    /// The previous implementation built a throwaway <see cref="PanelSettings"/>
    /// for the collapsed notch, which meant the user's chosen anchor, monitor and
    /// size were ignored. This reads the real settings so the notch and the panel
    /// both respect what the user configured, and only the size differs between
    /// the two states.
    /// </remarks>
    private void ApplyPlacement()
    {
        (double width, double height) = AppliedSize(_viewModel.IsExpanded);

        (double left, double top) = _placement.GetPosition(
            width,
            height,
            _viewModel.Anchor,
            _viewModel.MonitorIndex,
            PanelLayout.WindowMargin);

        (double, double)? clamped = _placement.ClampToVisibleScreen(left, top, width, height);
        (double finalLeft, double finalTop) = clamped ?? (left, top);

        Left = finalLeft;
        Top = finalTop;

    }

    /// <summary>
    /// Feeds the panel's own width to the responsive layout state.
    /// </summary>
    /// <remarks>
    /// The measurement comes from the panel border, not from the window, because
    /// the window also carries the outer margin. Classifying the window width
    /// would put the breakpoint boundary in the wrong place by that margin, and
    /// firing on <c>SizeChanged</c> keeps the breakpoint correct throughout the
    /// expand animation rather than only at the end.
    /// </remarks>
    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e) =>
        _viewModel.Layout.Update(e.NewSize.Width);

    private (double Width, double Height) AppliedSize(bool expanded) =>
        expanded
            ? (Math.Clamp(_viewModel.PanelWidth, PanelLayout.MinPanelWidth, PanelLayout.MaxPanelWidth) + (PanelLayout.WindowMargin * 2),
               Math.Clamp(_viewModel.PanelHeight, PanelLayout.MinPanelHeight, PanelLayout.MaxPanelHeight) + (PanelLayout.WindowMargin * 2))
            : (NotchWidth, NotchHeight);

    private void AnimateTo(bool expanded)
    {
        if (_isAnimating)
        {
            return;
        }

        (double targetWidth, double targetHeight) = AppliedSize(expanded);

        int durationMs = _viewModel.AnimationDurationMs;
        if (durationMs <= 0)
        {
            ApplySize(expanded);
            ApplyPlacement();
            return;
        }

        _isAnimating = true;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(durationMs);

        var widthAnimation = new DoubleAnimation(targetWidth, duration) { EasingFunction = ease };
        var heightAnimation = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var scaleAnimation = new DoubleAnimation(expanded ? 1 : 0.96, duration) { EasingFunction = ease };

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

        // Follow the animated size so the window stays centred on its anchor for
        // the whole animation instead of jumping at the end.
        ApplyPlacement();
    }

    private void ApplySize(bool expanded)
    {
        (double width, double height) = AppliedSize(expanded);
        Width = width;
        Height = height;
    }

    private void OnHotkeyPressed(object? sender, EventArgs e) =>
        Dispatcher.Invoke(TogglePanel);

    private void OnSecondInstanceAttempted(object? sender, EventArgs e) =>
        Dispatcher.Invoke(ShowFromTray);

    private void HideToTray()
    {
        _viewModel.Collapse();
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
        // the persistent surface, which is how users expect a floating utility to
        // behave.
        e.Cancel = true;
        HideToTray();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        // Never steal focus back; only ensure a collapsed notch stays visible.
        if (_viewModel.IsCollapsed && !IsVisible)
        {
            Show();
        }
    }

    private void OnNotchClicked(object sender, MouseButtonEventArgs e)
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
        RevealModule(ShellModule.Launcher);

    private void OnTraySettingsClicked(object sender, RoutedEventArgs e) =>
        RevealModule(ShellModule.Settings);

    private void OnTrayExitClicked(object sender, RoutedEventArgs e) => RequestExit();
}

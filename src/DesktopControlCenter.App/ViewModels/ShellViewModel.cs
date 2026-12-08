using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.App.ViewModels.Destinations;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;
using ThemeMode = DesktopControlCenter.Core.Models.ThemeMode;

namespace DesktopControlCenter.App.ViewModels;

/// <summary>Top-level destinations in the control panel.</summary>
public enum ShellDestination
{
    /// <summary>System overview dashboard.</summary>
    Overview = 0,

    /// <summary>Application launcher.</summary>
    Launcher = 1,

    /// <summary>Quick notes.</summary>
    Notes = 2,

    /// <summary>Tasks and calendar.</summary>
    Tasks = 3,

    /// <summary>Clipboard history.</summary>
    Clipboard = 4,

    /// <summary>Pomodoro timer and calculator.</summary>
    Tools = 5,

    /// <summary>Application settings.</summary>
    Settings = 6,
}

/// <summary>A selectable entry in the navigation rail.</summary>
/// <param name="Destination">Destination it opens.</param>
/// <param name="Label">Display label.</param>
/// <param name="Glyph">Segoe Fluent Icons glyph.</param>
public sealed record NavigationEntry(ShellDestination Destination, string Label, string Glyph);

/// <summary>
/// Owns panel state: expanded/collapsed, the active destination, theme and the
/// commands exposed by the floating shell.
/// </summary>
/// <remarks>
/// The floating window is driven entirely by these properties and commands; the
/// window's code-behind contains only window-chrome concerns.
/// </remarks>
public sealed partial class ShellViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IThemeWatcher _themeWatcher;
    private readonly Destinations.OverviewViewModel _overview;
    private readonly LauncherViewModel _launcher;
    private readonly NotesViewModel _notes;
    private readonly TasksViewModel _tasks;
    private readonly ClipboardViewModel _clipboard;
    private readonly ToolsViewModel _tools;
    private readonly SettingsViewModel _settingsViewModel;

    /// <summary>Creates the shell view model.</summary>
    /// <param name="settings">Settings provider.</param>
    /// <param name="themeWatcher">System theme watcher.</param>
    /// <param name="overview">Overview destination.</param>
    /// <param name="launcher">Launcher destination.</param>
    /// <param name="notes">Notes destination.</param>
    /// <param name="tasks">Tasks destination.</param>
    /// <param name="clipboard">Clipboard destination.</param>
    /// <param name="tools">Tools destination.</param>
    /// <param name="settingsViewModel">Settings destination.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ShellViewModel(
        ISettingsService settings,
        IThemeWatcher themeWatcher,
        Destinations.OverviewViewModel overview,
        LauncherViewModel launcher,
        NotesViewModel notes,
        TasksViewModel tasks,
        ClipboardViewModel clipboard,
        ToolsViewModel tools,
        SettingsViewModel settingsViewModel,
        ILogger<ShellViewModel> logger)
        : base(logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _themeWatcher = themeWatcher ?? throw new ArgumentNullException(nameof(themeWatcher));
        _overview = overview ?? throw new ArgumentNullException(nameof(overview));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _tools = tools ?? throw new ArgumentNullException(nameof(tools));
        _settingsViewModel = settingsViewModel ?? throw new ArgumentNullException(nameof(settingsViewModel));

        Navigation =
        [
            new NavigationEntry(ShellDestination.Overview, "Overview", "\uE9D9"),
            new NavigationEntry(ShellDestination.Launcher, "Launcher", "\uE721"),
            new NavigationEntry(ShellDestination.Notes, "Notes", "\uE70B"),
            new NavigationEntry(ShellDestination.Tasks, "Tasks", "\uE9D5"),
            new NavigationEntry(ShellDestination.Clipboard, "Clipboard", "\uE77F"),
            new NavigationEntry(ShellDestination.Tools, "Tools", "\uE916"),
            new NavigationEntry(ShellDestination.Settings, "Settings", "\uE713"),
        ];

        CurrentDestination = ShellDestination.Overview;
        _activeViewModel = _overview;
        _themeWatcher.ThemeChanged += OnSystemThemeChanged;
    }

    /// <summary>Raised when the shell should expand.</summary>
    public event EventHandler? ExpandRequested;

    /// <summary>Raised when the shell should collapse.</summary>
    public event EventHandler? CollapseRequested;

    /// <summary>Raised when the shell should hide to the tray.</summary>
    public event EventHandler? HideRequested;

    /// <summary>Raised when the user asked to exit the application.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Raised when the effective theme changes.</summary>
    public event EventHandler<ThemeMode>? ThemeChanged;

    /// <summary>Navigation rail entries.</summary>
    public ObservableCollection<NavigationEntry> Navigation { get; }

    /// <summary>True when the panel is in its expanded state.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                OnPropertyChanged(nameof(IsCollapsed));
                OnPropertyChanged(nameof(PanelVisibilityHint));
            }
        }
    }

    private bool _isExpanded;

    /// <summary>True when the panel is collapsed into the pill.</summary>
    public bool IsCollapsed => !IsExpanded;

    /// <summary>Description of the current state for accessibility announcements.</summary>
    public string PanelVisibilityHint => IsExpanded ? "Control centre expanded" : "Control centre collapsed";

    /// <summary>Currently selected destination.</summary>
    public ShellDestination CurrentDestination
    {
        get => _currentDestination;
        private set
        {
            if (SetProperty(ref _currentDestination, value))
            {
                OnPropertyChanged(nameof(IsOverviewSelected));
                OnPropertyChanged(nameof(IsLauncherSelected));
                OnPropertyChanged(nameof(IsNotesSelected));
                OnPropertyChanged(nameof(IsTasksSelected));
                OnPropertyChanged(nameof(IsClipboardSelected));
                OnPropertyChanged(nameof(IsToolsSelected));
                OnPropertyChanged(nameof(IsSettingsSelected));
            }
        }
    }

    private ShellDestination _currentDestination;

    /// <summary>View model bound to the content area.</summary>
    public ViewModelBase ActiveViewModel
    {
        get => _activeViewModel;
        private set => SetProperty(ref _activeViewModel, value);
    }

    private ViewModelBase _activeViewModel;

    /// <summary>Selected theme setting.</summary>
    public ThemeMode Theme
    {
        get => _settings.Current.Panel.Theme;
        set
        {
            if (_settings.Current.Panel.Theme == value)
            {
                return;
            }

            _settings.Current.Panel.Theme = value;
            OnPropertyChanged();
            ApplyTheme();
            _ = PersistAsync();
        }
    }

    /// <summary>True when the overview destination is active.</summary>
    public bool IsOverviewSelected => CurrentDestination == ShellDestination.Overview;

    /// <summary>True when the launcher destination is active.</summary>
    public bool IsLauncherSelected => CurrentDestination == ShellDestination.Launcher;

    /// <summary>True when the notes destination is active.</summary>
    public bool IsNotesSelected => CurrentDestination == ShellDestination.Notes;

    /// <summary>True when the tasks destination is active.</summary>
    public bool IsTasksSelected => CurrentDestination == ShellDestination.Tasks;

    /// <summary>True when the clipboard destination is active.</summary>
    public bool IsClipboardSelected => CurrentDestination == ShellDestination.Clipboard;

    /// <summary>True when the tools destination is active.</summary>
    public bool IsToolsSelected => CurrentDestination == ShellDestination.Tools;

    /// <summary>True when the settings destination is active.</summary>
    public bool IsSettingsSelected => CurrentDestination == ShellDestination.Settings;

    /// <summary>Panel width in device-independent pixels.</summary>
    public double PanelWidth => _settings.Current.Panel.PanelWidth;

    /// <summary>Panel height in device-independent pixels.</summary>
    public double PanelHeight => _settings.Current.Panel.PanelHeight;

    /// <summary>Animation duration requested by the user.</summary>
    public int AnimationDurationMs =>
        _settings.Current.Panel.ReduceMotion ? 0 : _settings.Current.Panel.AnimationDurationMs;

    /// <summary>Product name shown in the header.</summary>
    public string ProductName => Branding.ProductName;

    /// <summary>Shortcut hint shown on the collapsed pill.</summary>
    public string HotkeyHint => _settings.Current.Panel.GlobalHotkey;

    /// <summary>Applies the stored theme, creating the effective theme in the process.</summary>
    public void ApplyTheme()
    {
        ThemeMode effective = _settings.Current.Panel.Theme switch
        {
            ThemeMode.Light => ThemeMode.Light,
            ThemeMode.Dark => ThemeMode.Dark,
            _ => _themeWatcher.Current,
        };

        ThemeChanged?.Invoke(this, effective);
    }

    /// <summary>Starts theme watching and applies the initial theme.</summary>
    public void Initialize()
    {
        _themeWatcher.Start();
        ApplyTheme();
    }

    /// <summary>Expands the panel and refreshes the active destination.</summary>
    [RelayCommand]
    public async Task ExpandAsync()
    {
        if (IsExpanded)
        {
            return;
        }

        IsExpanded = true;
        ExpandRequested?.Invoke(this, EventArgs.Empty);
        await ActiveViewModel.ActivateAsync().ConfigureAwait(true);
    }

    /// <summary>Collapses the panel back to the pill.</summary>
    [RelayCommand]
    public void Collapse()
    {
        if (!IsExpanded)
        {
            return;
        }

        IsExpanded = false;
        CollapseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Toggles between expanded and collapsed.</summary>
    [RelayCommand]
    public async Task ToggleAsync()
    {
        if (IsExpanded)
        {
            Collapse();
        }
        else
        {
            await ExpandAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Shows a destination inside the panel, expanding it first.</summary>
    /// <param name="destination">Destination to show.</param>
    public async Task NavigateAsync(ShellDestination destination)
    {
        if (!IsExpanded)
        {
            await ExpandAsync().ConfigureAwait(true);
        }

        if (CurrentDestination == destination)
        {
            return;
        }

        await ActiveViewModel.DeactivateAsync().ConfigureAwait(true);

        CurrentDestination = destination;
        ActiveViewModel = destination switch
        {
            ShellDestination.Overview => _overview,
            ShellDestination.Launcher => _launcher,
            ShellDestination.Notes => _notes,
            ShellDestination.Tasks => _tasks,
            ShellDestination.Clipboard => _clipboard,
            ShellDestination.Tools => _tools,
            _ => _settingsViewModel,
        };

        await ActiveViewModel.ActivateAsync().ConfigureAwait(true);

        if (destination == ShellDestination.Launcher)
        {
            _launcher.FocusSearchRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Navigation command.</summary>
    /// <param name="destination">Destination to open.</param>
    [RelayCommand]
    private Task Navigate(ShellDestination destination) => NavigateAsync(destination);

    /// <summary>Hides the panel to the tray.</summary>
    [RelayCommand]
    private void Hide() => HideRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Requests application shutdown.</summary>
    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Cycles between light and dark, keeping the choice explicit.</summary>
    [RelayCommand]
    private void ToggleTheme()
    {
        ThemeMode effective = _settings.Current.Panel.Theme switch
        {
            ThemeMode.Dark => ThemeMode.Light,
            ThemeMode.Light => ThemeMode.Dark,
            _ => _themeWatcher.Current == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark,
        };

        Theme = effective;
    }

    private void OnSystemThemeChanged(object? sender, ThemeMode mode)
    {
        if (_settings.Current.Panel.Theme == ThemeMode.System)
        {
            ThemeChanged?.Invoke(this, mode);
        }
    }

    private async Task PersistAsync()
    {
        try
        {
            await _settings.SaveAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.LogWarning(ex, "The theme preference could not be saved.");
        }
    }

    /// <summary>Re-reads settings that affect the shell layout.</summary>
    public void RefreshLayout()
    {
        OnPropertyChanged(nameof(PanelWidth));
        OnPropertyChanged(nameof(PanelHeight));
        OnPropertyChanged(nameof(AnimationDurationMs));
        OnPropertyChanged(nameof(HotkeyHint));
        OnPropertyChanged(nameof(Theme));
        ApplyTheme();
    }
}

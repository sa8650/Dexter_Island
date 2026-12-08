using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.App.Themes;
using DesktopControlCenter.App.ViewModels.Destinations;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels;

/// <summary>The four top-level modules in the bottom navigation.</summary>
/// <remarks>
/// These are the only primary destinations. Productivity's own screens live
/// behind <see cref="ProductivitySection"/> so the navigation strip stays short.
/// </remarks>
public enum ShellModule
{
    /// <summary>Home dashboard.</summary>
    Home = 0,

    /// <summary>System performance dashboard.</summary>
    System = 1,

    /// <summary>Productivity hub.</summary>
    Productivity = 2,

    /// <summary>Application launcher.</summary>
    Launcher = 3,

    /// <summary>Settings.</summary>
    Settings = 4,
}

/// <summary>Screens inside the Productivity hub.</summary>
public enum ProductivitySection
{
    /// <summary>Clipboard history.</summary>
    Clipboard = 0,

    /// <summary>Notes list and editor.</summary>
    Notes = 1,

    /// <summary>Task list and calendar.</summary>
    Tasks = 2,

    /// <summary>Focus timer.</summary>
    Focus = 3,

    /// <summary>Calculator.</summary>
    Calculator = 4,
}

/// <summary>
/// A module entry in the bottom navigation strip.
/// </summary>
/// <remarks>
/// <see cref="IsSelected"/> lives on the item rather than the shell so each
/// navigation button can drive its own active state with a plain
/// <c>DataTrigger</c>. One property, one trigger, no converter gymnastics.
/// </remarks>
public sealed partial class NavigationEntry : ObservableObject
{
    /// <summary>Creates an entry.</summary>
    /// <param name="module">Module it opens.</param>
    /// <param name="id">Stable persisted identifier.</param>
    /// <param name="label">Accessible label and tooltip.</param>
    /// <param name="glyph">Segoe Fluent Icons glyph.</param>
    public NavigationEntry(ShellModule module, string id, string label, string glyph)
    {
        Module = module;
        Id = id;
        Label = label;
        Glyph = glyph;
    }

    /// <summary>Module this entry opens.</summary>
    public ShellModule Module { get; }

    /// <summary>Stable identifier used in settings.</summary>
    public string Id { get; }

    /// <summary>Accessible label and tooltip.</summary>
    public string Label { get; }

    /// <summary>Segoe Fluent Icons glyph.</summary>
    public string Glyph { get; }

    private bool _isSelected;

    /// <summary>True when this entry's module is the active one.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>A Productivity hub tab.</summary>
public sealed partial class ProductivityTab : ObservableObject
{
    /// <summary>Creates a tab.</summary>
    /// <param name="section">Section it opens.</param>
    /// <param name="label">Display label.</param>
    public ProductivityTab(ProductivitySection section, string label)
    {
        Section = section;
        Label = label;
    }

    /// <summary>Section this tab opens.</summary>
    public ProductivitySection Section { get; }

    /// <summary>Display label.</summary>
    public string Label { get; }

    private bool _isSelected;

    /// <summary>True when this tab's section is active.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// Owns panel state: expanded/collapsed, the active module, the active
/// Productivity section, the appearance preset and the window's commands.
/// </summary>
/// <remarks>
/// The floating window is driven entirely by these properties and commands. The
/// window's code-behind contains only window-chrome concerns such as placement
/// and animation.
/// </remarks>
public sealed partial class ShellViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IThemeWatcher _themeWatcher;
    private readonly OverviewViewModel _overview;
    private readonly SystemViewModel _system;
    private readonly LauncherViewModel _launcher;
    private readonly NotesViewModel _notes;
    private readonly TasksViewModel _tasks;
    private readonly ClipboardViewModel _clipboard;
    private readonly ToolsViewModel _tools;
    private readonly SettingsViewModel _settingsViewModel;

    private readonly Dictionary<ShellModule, ViewModelBase> _moduleViews;

    /// <summary>Creates the shell view model.</summary>
    /// <param name="settings">Settings provider.</param>
    /// <param name="themeWatcher">System theme watcher.</param>
    /// <param name="overview">Home dashboard.</param>
    /// <param name="system">System dashboard.</param>
    /// <param name="launcher">Launcher module.</param>
    /// <param name="notes">Notes section.</param>
    /// <param name="tasks">Tasks and calendar section.</param>
    /// <param name="clipboard">Clipboard section.</param>
    /// <param name="tools">Focus timer and calculator section.</param>
    /// <param name="settingsViewModel">Settings module.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ShellViewModel(
        ISettingsService settings,
        IThemeWatcher themeWatcher,
        OverviewViewModel overview,
        SystemViewModel system,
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
        _system = system ?? throw new ArgumentNullException(nameof(system));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _tools = tools ?? throw new ArgumentNullException(nameof(tools));
        _settingsViewModel = settingsViewModel ?? throw new ArgumentNullException(nameof(settingsViewModel));

        _moduleViews = new Dictionary<ShellModule, ViewModelBase>
        {
            [ShellModule.Home] = _overview,
            [ShellModule.System] = _system,
            [ShellModule.Productivity] = _clipboard,
            [ShellModule.Launcher] = _launcher,
            [ShellModule.Settings] = _settingsViewModel,
        };

        CultureInfo culture = CultureInfo.CurrentCulture;
        HeaderDate = DateTimeOffset.Now.ToString("ddd d MMM", culture);
        HeaderGreeting = Greeting(DateTimeOffset.Now.Hour);

        _activeViewModel = _overview;
        BuildNavigation();
        RaiseProductivitySelectionChanged();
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

    /// <summary>Raised when the effective appearance preset changes.</summary>
    public event EventHandler<ThemePreset>? ThemeChanged;

    /// <summary>Responsive width state shared with the views.</summary>
    public LayoutState Layout { get; } = new();

    /// <summary>Enabled modules, in the user's order.</summary>
    public ObservableCollection<NavigationEntry> Navigation { get; } = [];

    /// <summary>Productivity hub tabs.</summary>
    public IReadOnlyList<ProductivityTab> ProductivityTabs { get; } =
    [
        new(ProductivitySection.Clipboard, "Clipboard"),
        new(ProductivitySection.Notes, "Notes"),
        new(ProductivitySection.Tasks, "Tasks"),
        new(ProductivitySection.Focus, "Focus"),
        new(ProductivitySection.Calculator, "Calculator"),
    ];

    /// <summary>True when the Productivity tab strip needs horizontal scrolling.</summary>
    public bool HasProductivityOverflow => ProductivityTabs.Count > 4;

    // ---------------------------------------------------------------- state

    private bool _isExpanded;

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

    /// <summary>True when the panel is collapsed into the notch.</summary>
    public bool IsCollapsed => !IsExpanded;

    /// <summary>Description of the current state for accessibility announcements.</summary>
    public string PanelVisibilityHint => IsExpanded ? "Control centre expanded" : "Control centre collapsed";

    private ShellModule _currentModule = ShellModule.Home;

    /// <summary>Currently selected top-level module.</summary>
    public ShellModule CurrentModule
    {
        get => _currentModule;
        private set
        {
            if (SetProperty(ref _currentModule, value))
            {
                OnPropertyChanged(nameof(CurrentModuleTitle));
                OnPropertyChanged(nameof(HeaderSubtitle));
                OnPropertyChanged(nameof(IsProductivityModule));
                RaiseModuleSelectionChanged();
            }
        }
    }

    private ProductivitySection _productivitySection = ProductivitySection.Clipboard;

    /// <summary>Currently selected Productivity section.</summary>
    public ProductivitySection CurrentProductivitySection
    {
        get => _productivitySection;
        private set
        {
            if (SetProperty(ref _productivitySection, value))
            {
                RaiseProductivitySelectionChanged();
            }
        }
    }

    private ViewModelBase _activeViewModel;

    /// <summary>View model bound to the content area.</summary>
    public ViewModelBase ActiveViewModel
    {
        get => _activeViewModel;
        private set => SetProperty(ref _activeViewModel, value);
    }

    /// <summary>Title shown in the header for the current module.</summary>
    public string CurrentModuleTitle => CurrentModule switch
    {
        ShellModule.Home => "Home",
        ShellModule.System => "System",
        ShellModule.Productivity => "Productivity",
        ShellModule.Launcher => "Launcher",
        _ => "Settings",
    };

    /// <summary>Small contextual line under the title.</summary>
    public string HeaderSubtitle => CurrentModule switch
    {
        ShellModule.Home => $"{HeaderGreeting} · {HeaderDate}",
        ShellModule.System => "Live readings from this device",
        ShellModule.Productivity => "Everything stays on this machine",
        ShellModule.Launcher => "Applications, shortcuts and files",
        _ => "Appearance, modules and privacy",
    };

    /// <summary>Greeting used on the Home header.</summary>
    public string HeaderGreeting { get; }

    /// <summary>Today's date, formatted for the header.</summary>
    public string HeaderDate { get; }

    /// <summary>True when the Productivity hub is showing.</summary>
    public bool IsProductivityModule => CurrentModule == ShellModule.Productivity;

    // ------------------------------------------------------- selection flags

    /// <summary>True when Home is active.</summary>
    public bool IsHomeSelected => CurrentModule == ShellModule.Home;

    /// <summary>True when System is active.</summary>
    public bool IsSystemSelected => CurrentModule == ShellModule.System;

    /// <summary>True when Productivity is active.</summary>
    public bool IsProductivitySelected => CurrentModule == ShellModule.Productivity;

    /// <summary>True when Launcher is active.</summary>
    public bool IsLauncherSelected => CurrentModule == ShellModule.Launcher;

    /// <summary>True when Settings is active.</summary>
    public bool IsSettingsSelected => CurrentModule == ShellModule.Settings;

    /// <summary>True when the Clipboard section is active.</summary>
    public bool IsClipboardSectionSelected => CurrentProductivitySection == ProductivitySection.Clipboard;

    /// <summary>True when the Notes section is active.</summary>
    public bool IsNotesSectionSelected => CurrentProductivitySection == ProductivitySection.Notes;

    /// <summary>True when the Tasks section is active.</summary>
    public bool IsTasksSectionSelected => CurrentProductivitySection == ProductivitySection.Tasks;

    /// <summary>True when the Focus section is active.</summary>
    public bool IsFocusSectionSelected => CurrentProductivitySection == ProductivitySection.Focus;

    /// <summary>True when the Calculator section is active.</summary>
    public bool IsCalculatorSectionSelected => CurrentProductivitySection == ProductivitySection.Calculator;

    // ------------------------------------------------------------- settings

    /// <summary>Selected appearance preset.</summary>
    public ThemePreset Theme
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

    /// <summary>Panel width in device-independent pixels.</summary>
    public double PanelWidth => _settings.Current.Panel.PanelWidth;

    /// <summary>Where the panel docks, as configured by the user.</summary>
    public PanelAnchor Anchor => _settings.Current.Panel.Anchor;

    /// <summary>Monitor the panel prefers, or -1 for the primary display.</summary>
    public int MonitorIndex => _settings.Current.Panel.MonitorIndex;

    /// <summary>Panel height in device-independent pixels.</summary>
    public double PanelHeight => _settings.Current.Panel.PanelHeight;

    /// <summary>Animation duration requested by the user; zero when motion is reduced.</summary>
    public int AnimationDurationMs =>
        _settings.Current.Panel.ReduceMotion ? 0 : _settings.Current.Panel.AnimationDurationMs;

    /// <summary>Product name shown in the notch and header.</summary>
    public string ProductName => Branding.ProductName;

    /// <summary>Shortcut hint shown on the collapsed notch.</summary>
    public string HotkeyHint => _settings.Current.Panel.GlobalHotkey;

    /// <summary>Notch summary: the most useful single number available.</summary>
    public string NotchPrimary => _overview.CpuText;

    /// <summary>Notch secondary line.</summary>
    public string NotchSecondary => _overview.MemoryText;

    /// <summary>Battery percentage for the header, when a battery exists.</summary>
    public string BatteryText => _overview.HasBattery ? _overview.BatteryText : "Unavailable";

    /// <summary>True when the device reports a battery.</summary>
    public bool HasBattery => _overview.HasBattery;

    // ------------------------------------------------------------ lifecycle

    /// <summary>Starts theme watching and applies the initial appearance.</summary>
    public void Initialize()
    {
        _themeWatcher.Start();
        ApplyTheme();
    }

    /// <summary>Applies the stored appearance preset, resolving "follow Windows".</summary>
    public void ApplyTheme()
    {
        ThemePreset effective = ThemeManager.Resolve(
            _settings.Current.Panel.Theme,
            _themeWatcher.Current == Core.Models.ThemeMode.Light);

        ThemeChanged?.Invoke(this, effective);
    }

    /// <summary>Rebuilds the navigation strip from persisted module preferences.</summary>
    public void BuildNavigation()
    {
        (IReadOnlyList<string> order, IReadOnlyList<string> enabled) =
            ModuleOrdering.Resolve(_settings.Current.Panel.Modules);

        List<NavigationEntry> entries = [];
        foreach (string id in order)
        {
            if (!enabled.Contains(id, StringComparer.Ordinal))
            {
                continue;
            }

            NavigationEntry? entry = id switch
            {
                ModuleIds.Home => new(ShellModule.Home, id, "Home", "\uE80F"),
                ModuleIds.System => new(ShellModule.System, id, "System", "\uE9D9"),
                ModuleIds.Productivity => new(ShellModule.Productivity, id, "Productivity", "\uE8FD"),
                ModuleIds.Launcher => new(ShellModule.Launcher, id, "Launcher", "\uE721"),
                ModuleIds.Settings => new(ShellModule.Settings, id, "Settings", "\uE713"),
                _ => null,
            };

            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        Navigation.Clear();
        foreach (NavigationEntry entry in entries)
        {
            entry.IsSelected = entry.Module == CurrentModule;
            Navigation.Add(entry);
        }

        OnPropertyChanged(nameof(HasNavigationOverflow));
    }

    /// <summary>True when the navigation strip needs horizontal scrolling.</summary>
    public bool HasNavigationOverflow => Navigation.Count > 5;

    // ------------------------------------------------------------- commands

    /// <summary>Expands the panel and refreshes the active screen.</summary>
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

    /// <summary>Collapses the panel back to the notch.</summary>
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

    /// <summary>Shows a module, expanding the panel first.</summary>
    /// <param name="module">Module to show.</param>
    public async Task NavigateAsync(ShellModule module)
    {
        // A disabled module must explain itself rather than silently doing nothing.
        if (!Navigation.Any(entry => entry.Module == module))
        {
            ReportStatus($"{module} is turned off in Settings › Modules.");
            return;
        }

        if (!IsExpanded)
        {
            await ExpandAsync().ConfigureAwait(true);
        }

        if (CurrentModule == module)
        {
            if (module == ShellModule.Launcher)
            {
                _launcher.RequestSearchFocus();
            }

            return;
        }

        await ActiveViewModel.DeactivateAsync().ConfigureAwait(true);

        CurrentModule = module;

        if (module == ShellModule.Productivity)
        {
            // Re-opening Productivity returns to the section the user last used.
            ActiveViewModel = ViewForSection(CurrentProductivitySection);
        }
        else
        {
            ActiveViewModel = module switch
            {
                ShellModule.Home => _overview,
                ShellModule.System => _system,
                ShellModule.Launcher => _launcher,
                _ => _settingsViewModel,
            };
        }

        await ActiveViewModel.ActivateAsync().ConfigureAwait(true);

        if (module == ShellModule.Launcher)
        {
            _launcher.RequestSearchFocus();
        }
    }

    /// <summary>Switches the active Productivity section.</summary>
    /// <param name="section">Section to show.</param>
    public async Task SelectProductivitySectionAsync(ProductivitySection section)
    {
        if (CurrentProductivitySection == section && CurrentModule == ShellModule.Productivity)
        {
            return;
        }

        if (!IsExpanded)
        {
            await ExpandAsync().ConfigureAwait(true);
        }

        await ActiveViewModel.DeactivateAsync().ConfigureAwait(true);

        CurrentModule = ShellModule.Productivity;
        CurrentProductivitySection = section;
        ActiveViewModel = ViewForSection(section);

        await ActiveViewModel.ActivateAsync().ConfigureAwait(true);
    }

    /// <summary>Navigation command bound by the bottom strip.</summary>
    /// <param name="module">Module to open.</param>
    [RelayCommand]
    private Task Navigate(ShellModule module) => NavigateAsync(module);

    /// <summary>Productivity tab command.</summary>
    /// <param name="section">Section to open.</param>
    [RelayCommand]
    private Task SelectSection(ProductivitySection section) => SelectProductivitySectionAsync(section);

    /// <summary>Cycles forward through the four appearance presets.</summary>
    [RelayCommand]
    private void CycleTheme()
    {
        Theme = Theme switch
        {
            ThemePreset.PureBlack => ThemePreset.EmberDark,
            ThemePreset.EmberDark => ThemePreset.Vivid,
            ThemePreset.Vivid => ThemePreset.Silver,
            _ => ThemePreset.PureBlack,
        };

        ReportStatus($"Theme: {ThemeLabel(Theme)}");
    }

    /// <summary>Hides the panel to the tray.</summary>
    [RelayCommand]
    private void Hide() => HideRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Requests application shutdown.</summary>
    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Human-readable name of a preset.</summary>
    /// <param name="preset">Preset to describe.</param>
    public static string ThemeLabel(ThemePreset preset) => preset switch
    {
        ThemePreset.PureBlack => "Pure Black",
        ThemePreset.EmberDark => "Ember Dark",
        ThemePreset.Vivid => "Vivid",
        ThemePreset.Silver => "Silver",
        _ => "Follow Windows",
    };

    /// <summary>Re-reads settings that affect the shell layout.</summary>
    public void RefreshLayout()
    {
        OnPropertyChanged(nameof(PanelWidth));
        OnPropertyChanged(nameof(PanelHeight));
        OnPropertyChanged(nameof(AnimationDurationMs));
        OnPropertyChanged(nameof(HotkeyHint));
        OnPropertyChanged(nameof(Theme));
        BuildNavigation();
        ApplyTheme();
    }

    // ------------------------------------------------------------- internals

    private ViewModelBase ViewForSection(ProductivitySection section) => section switch
    {
        ProductivitySection.Notes => _notes,
        ProductivitySection.Tasks => _tasks,
        ProductivitySection.Focus => _tools,
        ProductivitySection.Calculator => _tools,
        _ => _clipboard,
    };

    private void OnSystemThemeChanged(object? sender, Core.Models.ThemeMode mode)
    {
        if (_settings.Current.Panel.Theme == ThemePreset.System)
        {
            ApplyTheme();
        }
    }

    private void RaiseModuleSelectionChanged()
    {
        OnPropertyChanged(nameof(IsHomeSelected));
        OnPropertyChanged(nameof(IsSystemSelected));
        OnPropertyChanged(nameof(IsProductivitySelected));
        OnPropertyChanged(nameof(IsLauncherSelected));
        OnPropertyChanged(nameof(IsSettingsSelected));

        foreach (NavigationEntry entry in Navigation)
        {
            entry.IsSelected = entry.Module == CurrentModule;
        }
    }

    private void RaiseProductivitySelectionChanged()
    {
        OnPropertyChanged(nameof(IsClipboardSectionSelected));
        OnPropertyChanged(nameof(IsNotesSectionSelected));
        OnPropertyChanged(nameof(IsTasksSectionSelected));
        OnPropertyChanged(nameof(IsFocusSectionSelected));
        OnPropertyChanged(nameof(IsCalculatorSectionSelected));

        foreach (ProductivityTab tab in ProductivityTabs)
        {
            tab.IsSelected = tab.Section == CurrentProductivitySection;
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
            Logger.LogWarning(ex, "The appearance preference could not be saved.");
        }
    }

    private static string Greeting(int hour) => hour switch
    {
        < 5 => "Good night",
        < 12 => "Good morning",
        < 18 => "Good afternoon",
        _ => "Good evening",
    };
}

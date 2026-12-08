using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>A selectable appearance preset shown as a swatch card.</summary>
public sealed partial class ThemeOptionViewModel : ObservableObject
{
    /// <summary>Creates an option.</summary>
    /// <param name="preset">Preset it selects.</param>
    /// <param name="label">Display name.</param>
    /// <param name="description">One-line description.</param>
    /// <param name="surface">Swatch background for the preview.</param>
    /// <param name="accent">Swatch accent for the preview.</param>
    public ThemeOptionViewModel(
        ThemePreset preset,
        string label,
        string description,
        string surface,
        string accent)
    {
        Preset = preset;
        Label = label;
        Description = description;
        Surface = surface;
        Accent = accent;
    }

    /// <summary>Preset this option selects.</summary>
    public ThemePreset Preset { get; }

    /// <summary>Display name.</summary>
    public string Label { get; }

    /// <summary>One-line description.</summary>
    public string Description { get; }

    /// <summary>Swatch background colour.</summary>
    public string Surface { get; }

    /// <summary>Swatch accent colour.</summary>
    public string Accent { get; }

    private bool _isSelected;

    /// <summary>True when this preset is the active one.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>A module row in the Modules settings section.</summary>
public sealed partial class ModuleOptionViewModel : ObservableObject
{
    private readonly Action _changed;

    /// <summary>Creates a module row.</summary>
    /// <param name="id">Stable module identifier.</param>
    /// <param name="label">Display name.</param>
    /// <param name="isEnabled">Whether it is currently shown in the strip.</param>
    /// <param name="canDisable">False for modules that must always be available.</param>
    /// <param name="changed">Callback invoked after a change.</param>
    public ModuleOptionViewModel(string id, string label, bool isEnabled, bool canDisable, Action changed)
    {
        Id = id;
        Label = label;
        _isEnabled = isEnabled;
        CanDisable = canDisable;
        _changed = changed;
    }

    /// <summary>Stable module identifier.</summary>
    public string Id { get; }

    /// <summary>Display name.</summary>
    public string Label { get; }

    /// <summary>False for Home and Settings, which cannot be hidden.</summary>
    public bool CanDisable { get; }

    /// <summary>True when the module appears in the navigation strip.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (!CanDisable)
            {
                return;
            }

            if (SetProperty(ref _isEnabled, value))
            {
                _changed();
            }
        }
    }

    private bool _isEnabled;

    /// <summary>Explains why a locked module cannot be turned off.</summary>
    public string LockedNote => CanDisable ? string.Empty : "Always shown";
}

/// <summary>
/// Settings destination: appearance, modules, placement, shortcuts, startup,
/// monitoring frequency, clipboard retention, data location and backup.
/// </summary>
public sealed partial class SettingsViewModel : ViewModels.ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IStartupService _startup;
    private readonly IHotkeyService _hotkey;
    private readonly IDatabase _database;
    private readonly MonitoringService _monitoring;
    private readonly AppPaths _paths;

    /// <summary>Creates the settings view model.</summary>
    /// <param name="settings">Settings provider.</param>
    /// <param name="startup">Startup registration.</param>
    /// <param name="hotkey">Global shortcut service.</param>
    /// <param name="database">Database owner, used for backups.</param>
    /// <param name="monitoring">Monitoring service, used for live interval changes.</param>
    /// <param name="paths">Owned folder layout.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public SettingsViewModel(
        ISettingsService settings,
        IStartupService startup,
        IHotkeyService hotkey,
        IDatabase database,
        MonitoringService monitoring,
        AppPaths paths,
        ILogger<SettingsViewModel> logger)
        : base(logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));
        _hotkey = hotkey ?? throw new ArgumentNullException(nameof(hotkey));
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _monitoring = monitoring ?? throw new ArgumentNullException(nameof(monitoring));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));

        BuildModuleOptions();
        NotifyThemeSelection();
    }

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
            NotifyThemeSelection();
            _ = PersistAsync();
        }
    }

    /// <summary>The four appearance presets, in presentation order.</summary>
    public IReadOnlyList<ThemeOptionViewModel> ThemeOptions { get; } =
    [
        new(ThemePreset.PureBlack, "Pure Black", "True black surfaces with a cool accent", "#000000", "#4C8DFF"),
        new(ThemePreset.EmberDark, "Ember Dark", "Warm charcoal with an ember accent", "#141110", "#FF8A4C"),
        new(ThemePreset.Vivid, "Vivid", "Deep indigo with a saturated accent", "#0D1024", "#7C6BFF"),
        new(ThemePreset.Silver, "Silver", "Light neutral surfaces for daylight", "#F5F6F8", "#2563EB"),
    ];

    /// <summary>True when the follow-Windows preset is selected.</summary>
    public bool IsSystemTheme => Theme == ThemePreset.System;

    /// <summary>Modules available to the navigation strip.</summary>
    public ObservableCollection<ModuleOptionViewModel> Modules { get; } = [];

    /// <summary>Selected docking anchor.</summary>
    public PanelAnchor Anchor
    {
        get => _settings.Current.Panel.Anchor;
        set
        {
            if (_settings.Current.Panel.Anchor == value)
            {
                return;
            }

            _settings.Current.Panel.Anchor = value;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Start with Windows.</summary>
    public bool LaunchAtStartup
    {
        get => _settings.Current.Panel.LaunchAtStartup;
        set
        {
            if (_settings.Current.Panel.LaunchAtStartup == value)
            {
                return;
            }

            OperationResult<bool> result = _startup.SetEnabled(value);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.Error;
                OnPropertyChanged();
                return;
            }

            _settings.Current.Panel.LaunchAtStartup = value;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>True when the platform supports automatic startup.</summary>
    public bool IsStartupSupported => _startup.IsSupported;

    /// <summary>Global panel shortcut text.</summary>
    public string GlobalHotkey
    {
        get => _settings.Current.Panel.GlobalHotkey;
        set => SetHotkey(value, isLauncherHotkey: false);
    }

    /// <summary>Global launcher shortcut text.</summary>
    public string LauncherHotkey
    {
        get => _settings.Current.Panel.LauncherHotkey;
        set => SetHotkey(value, isLauncherHotkey: true);
    }

    /// <summary>Monitoring interval in seconds.</summary>
    public double SampleIntervalSeconds
    {
        get => _settings.Current.Monitor.SampleIntervalMs / 1000.0;
        set
        {
            int milliseconds = (int)Math.Round(Math.Clamp(
                value * 1000,
                SettingsValidator.MinSampleIntervalMs,
                SettingsValidator.MaxSampleIntervalMs));

            if (_settings.Current.Monitor.SampleIntervalMs == milliseconds)
            {
                return;
            }

            _settings.Current.Monitor.SampleIntervalMs = milliseconds;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SampleIntervalText));
            _monitoring.ApplySettings(_settings.Current.Monitor);
            _ = PersistAsync();
        }
    }

    /// <summary>Interval description.</summary>
    public string SampleIntervalText =>
        $"Sampling every {SampleIntervalSeconds:0.#} s";

    /// <summary>Collect CPU temperatures where supported.</summary>
    public bool IncludeTemperatures
    {
        get => _settings.Current.Monitor.IncludeTemperatures;
        set
        {
            if (_settings.Current.Monitor.IncludeTemperatures == value)
            {
                return;
            }

            _settings.Current.Monitor.IncludeTemperatures = value;
            OnPropertyChanged();
            _monitoring.ApplySettings(_settings.Current.Monitor);
            _ = PersistAsync();
        }
    }

    /// <summary>Collect GPU utilisation where supported.</summary>
    public bool IncludeGpu
    {
        get => _settings.Current.Monitor.IncludeGpu;
        set
        {
            if (_settings.Current.Monitor.IncludeGpu == value)
            {
                return;
            }

            _settings.Current.Monitor.IncludeGpu = value;
            OnPropertyChanged();
            _monitoring.ApplySettings(_settings.Current.Monitor);
            _ = PersistAsync();
        }
    }

    /// <summary>Keep sampling while collapsed.</summary>
    public bool MonitorWhileCollapsed
    {
        get => _settings.Current.Monitor.MonitorWhileCollapsed;
        set
        {
            if (_settings.Current.Monitor.MonitorWhileCollapsed == value)
            {
                return;
            }

            _settings.Current.Monitor.MonitorWhileCollapsed = value;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Clipboard retention limit.</summary>
    public double ClipboardRetention
    {
        get => _settings.Current.Clipboard.RetentionLimit;
        set
        {
            int clamped = (int)Math.Round(Math.Clamp(
                value, SettingsValidator.MinClipboardRetention, SettingsValidator.MaxClipboardRetention));

            if (_settings.Current.Clipboard.RetentionLimit == clamped)
            {
                return;
            }

            _settings.Current.Clipboard.RetentionLimit = clamped;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Reduce motion for accessibility.</summary>
    public bool ReduceMotion
    {
        get => _settings.Current.Panel.ReduceMotion;
        set
        {
            if (_settings.Current.Panel.ReduceMotion == value)
            {
                return;
            }

            _settings.Current.Panel.ReduceMotion = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AnimationDurationText));
            _ = PersistAsync();
        }
    }

    /// <summary>Animation duration description.</summary>
    public string AnimationDurationText =>
        ReduceMotion ? "Animations disabled" : $"{_settings.Current.Panel.AnimationDurationMs} ms";

    /// <summary>Panel width in device-independent pixels.</summary>
    public double PanelWidth
    {
        get => _settings.Current.Panel.PanelWidth;
        set
        {
            double clamped = Math.Clamp(value, PanelLayout.MinPanelWidth, PanelLayout.MaxPanelWidth);
            if (Math.Abs(_settings.Current.Panel.PanelWidth - clamped) < 0.5)
            {
                return;
            }

            _settings.Current.Panel.PanelWidth = clamped;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Panel height, clamped to the supported range.</summary>
    public double PanelHeight
    {
        get => _settings.Current.Panel.PanelHeight;
        set
        {
            double clamped = Math.Clamp(value, PanelLayout.MinPanelHeight, PanelLayout.MaxPanelHeight);
            if (Math.Abs(_settings.Current.Panel.PanelHeight - clamped) < 0.5)
            {
                return;
            }

            _settings.Current.Panel.PanelHeight = clamped;
            OnPropertyChanged();
            _ = PersistAsync();
        }
    }

    /// <summary>Root folder holding every local file the application owns.</summary>
    public string DataFolder => _paths.Root;

    /// <summary>Product name and version caption.</summary>
    public string VersionText => $"{Branding.ProductName} {Branding.Version}";

    /// <summary>Privacy statement shown in the settings view.</summary>
    public string PrivacyStatement =>
        "Everything is stored on this device. There is no account, no telemetry and no network upload. " +
        "Clipboard capture is off until you turn it on, and passwords cannot be detected reliably, " +
        "so keep capture off around sensitive content.";

    /// <summary>Selects a theme.</summary>
    /// <param name="mode">Theme to apply.</param>
    /// <summary>Selects an appearance preset.</summary>
    /// <param name="preset">Preset to apply.</param>
    [RelayCommand]
    private void SetTheme(ThemePreset preset) => Theme = preset;

    /// <summary>Moves a module earlier or later in the navigation strip.</summary>
    /// <param name="request">Module and direction, packaged by the view.</param>
    [RelayCommand]
    private void MoveModule(Converters.ModuleMoveRequest? request)
    {
        if (request?.Module is not ModuleOptionViewModel module)
        {
            return;
        }

        int index = Modules.IndexOf(module);
        int target = index + request.Offset;
        if (index < 0 || target < 0 || target >= Modules.Count)
        {
            return;
        }

        Modules.Move(index, target);
        PersistModulePreferences();
    }

    /// <summary>Restores the default module set and order.</summary>
    [RelayCommand]
    private void ResetModules()
    {
        _settings.Current.Panel.Modules = new ModulePreferences();
        BuildModuleOptions();
        PersistModulePreferences();
        StatusMessage = "Modules restored to defaults";
    }

    /// <summary>Selects a docking anchor.</summary>
    /// <param name="anchor">Anchor to apply.</param>
    [RelayCommand]
    private void SetAnchor(PanelAnchor anchor) => Anchor = anchor;

    /// <summary>Creates a database backup in the backups folder.</summary>
    [RelayCommand]
    private async Task BackupDatabase()
    {
        await RunGuardedAsync(
            async ct =>
            {
                string path = await _database.BackupAsync(ct).ConfigureAwait(true);
                StatusMessage = $"Backup written to {Path.GetFileName(path)}";
            },
            "The backup could not be created.").ConfigureAwait(true);
    }

    /// <summary>Opens the application's data folder in Explorer.</summary>
    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            _paths.EnsureCreated();
            Process.Start(new ProcessStartInfo
            {
                FileName = _paths.Root,
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ErrorMessage = "The data folder could not be opened. " + ex.Message;
        }
    }

    /// <summary>Restores every setting to its default value.</summary>
    [RelayCommand]
    private async Task ResetSettings()
    {
        await RunGuardedAsync(
            async ct =>
            {
                AppSettings reset = await _settings.ResetAsync(ct).ConfigureAwait(true);
                _monitoring.ApplySettings(reset.Monitor);
                RaiseAll();
                StatusMessage = "Settings restored to defaults";
            },
            "The settings could not be reset.").ConfigureAwait(true);
    }

    private void SetHotkey(string value, bool isLauncherHotkey)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return;
        }

        if (!isLauncherHotkey)
        {
            OperationResult<bool> result = _hotkey.Register(trimmed);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.Error;
                OnPropertyChanged();
                return;
            }

            _settings.Current.Panel.GlobalHotkey = trimmed;
        }
        else
        {
            OperationResult<HotkeyGesture> parsed = HotkeyGesture.Parse(trimmed);
            if (!parsed.IsSuccess)
            {
                ErrorMessage = parsed.Error;
                OnPropertyChanged();
                return;
            }

            // The launcher shortcut is handled by the same registration surface;
            // a failure is surfaced rather than silently ignored.
            _settings.Current.Panel.LauncherHotkey = trimmed;
        }

        OnPropertyChanged(isLauncherHotkey ? nameof(LauncherHotkey) : nameof(GlobalHotkey));
        StatusMessage = "Shortcut saved";
        _ = PersistAsync();
    }

    private async Task PersistAsync()
    {
        try
        {
            OperationResult<bool> result = await _settings.SaveAsync().ConfigureAwait(true);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.Error;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = "The settings could not be saved. " + ex.Message;
        }
    }

    private void NotifyThemeSelection()
    {
        foreach (ThemeOptionViewModel option in ThemeOptions)
        {
            option.IsSelected = option.Preset == Theme;
        }

        OnPropertyChanged(nameof(IsSystemTheme));
    }

    /// <summary>Rebuilds the module rows from persisted preferences.</summary>
    public void BuildModuleOptions()
    {
        (IReadOnlyList<string> order, IReadOnlyList<string> enabled) =
            ModuleOrdering.Resolve(_settings.Current.Panel.Modules);

        Modules.Clear();
        foreach (string id in order)
        {
            Modules.Add(new ModuleOptionViewModel(
                id,
                ModuleLabel(id),
                enabled.Contains(id, StringComparer.Ordinal),
                ModuleIds.CanBeDisabled(id),
                PersistModulePreferences));
        }
    }

    /// <summary>Writes the current module rows back to settings.</summary>
    private void PersistModulePreferences()
    {
        _settings.Current.Panel.Modules = new ModulePreferences
        {
            EnabledModules = [.. Modules.Where(m => m.IsEnabled).Select(m => m.Id)],
            ModuleOrder = [.. Modules.Select(m => m.Id)],
        };

        StatusMessage = "Modules updated";
        _ = PersistAsync();
    }

    private static string ModuleLabel(string id) => id switch
    {
        ModuleIds.Home => "Home",
        ModuleIds.System => "System",
        ModuleIds.Productivity => "Productivity",
        ModuleIds.Launcher => "Launcher",
        ModuleIds.Settings => "Settings",
        _ => id,
    };

    private void RaiseAll()
    {
        OnPropertyChanged(nameof(Theme));
        NotifyThemeSelection();
        OnPropertyChanged(nameof(Anchor));
        OnPropertyChanged(nameof(LaunchAtStartup));
        OnPropertyChanged(nameof(GlobalHotkey));
        OnPropertyChanged(nameof(LauncherHotkey));
        OnPropertyChanged(nameof(SampleIntervalSeconds));
        OnPropertyChanged(nameof(SampleIntervalText));
        OnPropertyChanged(nameof(IncludeTemperatures));
        OnPropertyChanged(nameof(IncludeGpu));
        OnPropertyChanged(nameof(MonitorWhileCollapsed));
        OnPropertyChanged(nameof(ClipboardRetention));
        OnPropertyChanged(nameof(ReduceMotion));
        OnPropertyChanged(nameof(AnimationDurationText));
        OnPropertyChanged(nameof(PanelWidth));
        OnPropertyChanged(nameof(PanelHeight));
        BuildModuleOptions();
    }
}

using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.Logging;
using ThemeMode = DesktopControlCenter.Core.Models.ThemeMode;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>
/// Settings destination: appearance, placement, shortcuts, startup, monitoring
/// frequency, clipboard retention, data location and backup.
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
    }

    /// <summary>Selected theme.</summary>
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
            NotifyThemeSelection();
            _ = PersistAsync();
        }
    }

    /// <summary>True when the light theme is selected.</summary>
    public bool IsLightTheme => Theme == ThemeMode.Light;

    /// <summary>True when the dark theme is selected.</summary>
    public bool IsDarkTheme => Theme == ThemeMode.Dark;

    /// <summary>True when the system theme is selected.</summary>
    public bool IsSystemTheme => Theme == ThemeMode.System;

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
            double clamped = Math.Clamp(value, 420, 800);
            if (Math.Abs(_settings.Current.Panel.PanelWidth - clamped) < 0.5)
            {
                return;
            }

            _settings.Current.Panel.PanelWidth = clamped;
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
    [RelayCommand]
    private void SetTheme(ThemeMode mode) => Theme = mode;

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
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsSystemTheme));
    }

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
    }
}

using System.IO;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using ThemeMode = DesktopControlCenter.Core.Models.ThemeMode;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Reads the Windows "app mode" theme from the personalise registry key and
/// raises an event when the user switches between light and dark.
/// </summary>
public sealed class WindowsThemeWatcher : IThemeWatcher
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private readonly ILogger<WindowsThemeWatcher> _logger;
    private bool _started;
    private bool _disposed;

    /// <summary>Creates the watcher.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsThemeWatcher(ILogger<WindowsThemeWatcher> logger) =>
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public ThemeMode Current => ReadSystemTheme();

    /// <inheritdoc />
    public event EventHandler<ThemeMode>? ThemeChanged;

    /// <inheritdoc />
    public void Start()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        _logger.LogInformation("Theme watcher started.");
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            ThemeMode theme = ReadSystemTheme();
            ThemeChanged?.Invoke(this, theme);
        }
    }

    /// <summary>Reads the current Windows app theme, defaulting to dark when unknown.</summary>
    public static ThemeMode ReadSystemTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, writable: false);
            if (key?.GetValue(AppsUseLightThemeValue) is int useLight)
            {
                return useLight == 0 ? ThemeMode.Dark : ThemeMode.Light;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Reading the theme is cosmetic; fall through to the default.
        }

        return ThemeMode.Dark;
    }

    /// <summary>Stops watching for theme changes.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_started)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _started = false;
        }
    }
}

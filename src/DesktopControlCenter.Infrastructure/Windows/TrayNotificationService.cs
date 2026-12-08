using System.IO;
using System.Windows;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Presents local notifications through the tray icon's balloon tip, which works
/// without any remote service and without registering a Windows app identity.
/// </summary>
/// <remarks>
/// Notifications only appear while the application is running; this is stated in
/// the UI and in docs/FEATURES.md. Nothing is queued for later delivery.
/// </remarks>
public sealed class TrayNotificationService : INotificationService
{
    private readonly ILogger<TrayNotificationService> _logger;
    private readonly Func<ITrayIconHandle?> _trayIconAccessor;

    /// <summary>Creates the service.</summary>
    /// <param name="trayIconAccessor">Accessor returning the live tray icon, or null before it exists.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public TrayNotificationService(Func<ITrayIconHandle?> trayIconAccessor, ILogger<TrayNotificationService> logger)
    {
        _trayIconAccessor = trayIconAccessor ?? throw new ArgumentNullException(nameof(trayIconAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public bool IsSupported => OperatingSystem.IsWindows();

    /// <inheritdoc />
    public void Notify(string title, string message, bool isWarning = false)
    {
        if (!IsSupported)
        {
            return;
        }

        ITrayIconHandle? icon = _trayIconAccessor();
        if (icon is null)
        {
            _logger.LogInformation("Notification suppressed because the tray icon is not available.");
            return;
        }

        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            try
            {
                icon.ShowBalloon(title, message, isWarning);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
            {
                _logger.LogWarning(ex, "The notification could not be shown.");
            }
        });
    }
}

/// <summary>Abstraction over the tray icon so the notification service stays testable.</summary>
public interface ITrayIconHandle
{
    /// <summary>Shows a balloon tip.</summary>
    /// <param name="title">Title line.</param>
    /// <param name="message">Body text.</param>
    /// <param name="isWarning">Whether to use the warning icon.</param>
    void ShowBalloon(string title, string message, bool isWarning);
}

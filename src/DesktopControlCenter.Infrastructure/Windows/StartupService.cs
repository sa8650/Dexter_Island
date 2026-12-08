using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// Registers the application in the per-user <c>Run</c> key so Windows starts it
/// at sign-in. No elevation is required and no machine-wide key is touched.
/// </summary>
public sealed class StartupService : IStartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DesktopControlCenter";

    private readonly ILogger<StartupService> _logger;

    /// <summary>Creates the service.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public StartupService(ILogger<StartupService> logger) =>
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public bool IsSupported { get; } = OperatingSystem.IsWindows();

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            if (!IsSupported)
            {
                return false;
            }

            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                return key?.GetValue(ValueName) is string value && value.Length > 0;
            }
            catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
            {
                _logger.LogWarning(ex, "Could not read the startup registration.");
                return false;
            }
        }
    }

    /// <inheritdoc />
    public OperationResult<bool> SetEnabled(bool enabled)
    {
        if (!IsSupported)
        {
            return OperationResult.Fail("Automatic startup is only supported on Windows.");
        }

        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (enabled)
            {
                string? executable = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(executable))
                {
                    return OperationResult.Fail("The application path could not be determined.");
                }

                string command = string.Format(
                    CultureInfo.InvariantCulture, "\"{0}\" --startup", executable);
                key.SetValue(ValueName, command, RegistryValueKind.String);
                _logger.LogInformation("Registered the application to start with Windows.");
            }
            else
            {
                if (key.GetValue(ValueName) is not null)
                {
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                }

                _logger.LogInformation("Removed the startup registration.");
            }

            return OperationResult.Ok();
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            _logger.LogWarning(ex, "Could not change the startup registration.");
            return OperationResult.Fail(
                "Windows did not allow the startup setting to be changed. " + ex.Message);
        }
    }

    /// <summary>
    /// True when the current process was started by the startup registration,
    /// which the app uses to start collapsed instead of stealing attention.
    /// </summary>
    public static bool WasStartedByWindows
    {
        get
        {
            string[] args = Environment.GetCommandLineArgs();
            return args.Any(a => string.Equals(a, "--startup", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Verifies that the registered command still points at this executable, so a
    /// moved or upgraded installation does not leave a stale entry behind.
    /// </summary>
    public static bool IsRegistrationStale()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            if (key?.GetValue(ValueName) is not string value)
            {
                return false;
            }

            string registered = value.Trim().Trim('"');
            string current = Environment.ProcessPath ?? string.Empty;
            return !string.Equals(registered, current, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            Debug.WriteLine(ex);
            return false;
        }
    }
}

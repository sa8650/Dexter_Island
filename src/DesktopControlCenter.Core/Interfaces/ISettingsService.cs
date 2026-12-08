using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Interfaces;

/// <summary>
/// Loads and persists <see cref="AppSettings"/>. Implementations must never
/// throw on malformed input: a corrupt settings file degrades to defaults and
/// the damaged file is moved aside so the user can recover it.
/// </summary>
public interface ISettingsService
{
    /// <summary>The settings currently in effect. Always a usable object.</summary>
    AppSettings Current { get; }

    /// <summary>Raised after <see cref="Current"/> has been replaced by a load or save.</summary>
    event EventHandler<AppSettings>? SettingsChanged;

    /// <summary>Reads settings from disk, falling back to validated defaults.</summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes the current settings to disk.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<OperationResult<bool>> SaveAsync(CancellationToken cancellationToken = default);

    /// <summary>Validates, stores and persists a replacement settings object.</summary>
    /// <param name="settings">New settings to apply.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<OperationResult<bool>> UpdateAsync(AppSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Restores factory defaults in memory and on disk.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<AppSettings> ResetAsync(CancellationToken cancellationToken = default);

    /// <summary>Path of the settings file in use.</summary>
    string SettingsFilePath { get; }
}

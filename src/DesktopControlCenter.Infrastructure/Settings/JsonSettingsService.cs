using System.IO;
using System.Text.Json;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Settings;

/// <summary>
/// Persists <see cref="AppSettings"/> as a single indented JSON document.
/// Writes are atomic (temporary file + replace) so a crash or power loss can
/// never leave a half-written settings file behind.
/// </summary>
public sealed class JsonSettingsService : ISettingsService, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly AppPaths _paths;
    private readonly ILogger<JsonSettingsService> _logger;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private AppSettings _current = new();

    /// <summary>Creates the service.</summary>
    /// <param name="paths">Folder layout owned by the application.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public JsonSettingsService(AppPaths paths, ILogger<JsonSettingsService> logger)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public AppSettings Current => _current;

    /// <inheritdoc />
    public string SettingsFilePath => _paths.SettingsFile;

    /// <inheritdoc />
    public event EventHandler<AppSettings>? SettingsChanged;

    /// <inheritdoc />
    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        _paths.EnsureCreated();
        string file = _paths.SettingsFile;

        if (!File.Exists(file))
        {
            _logger.LogInformation("No settings file found; using defaults.");
            _current = SettingsValidator.Normalize(new AppSettings());
            return _current;
        }

        try
        {
            await using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            AppSettings? loaded = await JsonSerializer
                .DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            _current = SettingsValidator.Normalize(loaded);
            _logger.LogInformation("Settings loaded from disk.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Settings file could not be read; falling back to defaults.");
            QuarantineCorruptFile(file);
            _current = SettingsValidator.Normalize(new AppSettings());
        }

        SettingsChanged?.Invoke(this, _current);
        return _current;
    }

    /// <inheritdoc />
    public async Task<OperationResult<bool>> SaveAsync(CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _paths.EnsureCreated();
            string file = _paths.SettingsFile;
            string temp = file + ".tmp";

            AppSettings snapshot = SettingsValidator.Normalize(_current);

            await using (FileStream stream = new(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer
                    .SerializeAsync(stream, snapshot, SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temp, file, overwrite: true);
            _logger.LogInformation("Settings saved.");
            return OperationResult.Ok();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogError(ex, "Failed to persist settings.");
            return OperationResult.Fail($"Could not save settings: {ex.Message}");
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<OperationResult<bool>> UpdateAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _current = SettingsValidator.Normalize(settings);
        SettingsChanged?.Invoke(this, _current);

        return await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AppSettings> ResetAsync(CancellationToken cancellationToken = default)
    {
        _current = SettingsValidator.Normalize(new AppSettings());
        SettingsChanged?.Invoke(this, _current);
        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return _current;
    }

    /// <summary>Releases the internal write lock.</summary>
    public void Dispose() => _writeLock.Dispose();

    private void QuarantineCorruptFile(string file)
    {
        try
        {
            string backup = Path.Combine(
                _paths.BackupsFolder,
                $"settings-corrupt-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
            Directory.CreateDirectory(_paths.BackupsFolder);
            File.Copy(file, backup, overwrite: true);
            _logger.LogInformation("Preserved the unreadable settings file in the backups folder.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not preserve the unreadable settings file.");
        }
    }
}

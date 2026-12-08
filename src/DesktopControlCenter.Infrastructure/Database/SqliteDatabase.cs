using System.Data;
using System.Diagnostics;
using System.IO;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>
/// SQLite-backed <see cref="IDatabase"/> implementation.
/// </summary>
/// <remarks>
/// <para>
/// The database is a single file inside the application's data folder. Every
/// statement in the application is parameterised; no SQL is built by string
/// concatenation.
/// </para>
/// <para>
/// Schema changes are applied through an ordered migration list. The applied
/// version is stored in <c>PRAGMA user_version</c>, which is atomic with the
/// surrounding transaction, so a failed migration leaves the database at its
/// previous version instead of half-migrated.
/// </para>
/// <para>
/// The file is NOT encrypted. See docs/SECURITY.md.
/// </para>
/// </remarks>
public sealed class SqliteDatabase : IDatabase, IDisposable
{
    private readonly AppPaths _paths;
    private readonly ILogger<SqliteDatabase> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private readonly string _connectionString;
    private bool _initialized;

    /// <summary>Creates the database accessor.</summary>
    /// <param name="paths">Folder layout owned by the application.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public SqliteDatabase(AppPaths paths, ILogger<SqliteDatabase> logger)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = paths.DatabaseFile,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
            DefaultTimeout = 15,
        }.ToString();
    }

    /// <inheritdoc />
    public string DatabasePath => _paths.DatabaseFile;

    /// <inheritdoc />
    public int CurrentSchemaVersion { get; private set; }

    /// <summary>Number of migrations defined in this build.</summary>
    public static int TargetSchemaVersion => Migrations.Count;

    /// <inheritdoc />
    public async Task<int> InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return CurrentSchemaVersion;
        }

        await _initLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return CurrentSchemaVersion;
            }

            Directory.CreateDirectory(_paths.DatabaseFolder);

            await using SqliteConnection connection = new(_connectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            await ApplyPragmasAsync(connection, cancellationToken).ConfigureAwait(false);

            int version = await ReadUserVersionAsync(connection, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Database opened. Schema version {Version}.", version);

            await RunMigrationsAsync(connection, version, cancellationToken).ConfigureAwait(false);

            CurrentSchemaVersion = await ReadUserVersionAsync(connection, cancellationToken).ConfigureAwait(false);
            _initialized = true;

            _logger.LogInformation("Database ready at schema version {Version}.", CurrentSchemaVersion);
            return CurrentSchemaVersion;
        }
        finally
        {
            _initLock.Release();
        }
    }

    /// <summary>Opens a new connection to the database.</summary>
    /// <param name="cancellationToken">Cancels the open operation.</param>
    public async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (!_initialized)
        {
            await InitializeAsync(cancellationToken).ConfigureAwait(false);
        }

        SqliteConnection connection = new(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await ApplyPragmasAsync(connection, cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<string> BackupAsync(CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_paths.BackupsFolder);
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        string target = Path.Combine(_paths.BackupsFolder, $"desktop-control-center-{stamp}.db");

        await using SqliteConnection source = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        SqliteConnectionStringBuilder builder = new(_connectionString)
        {
            DataSource = target,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };

        await using SqliteConnection destination = new(builder.ToString());
        await destination.OpenAsync(cancellationToken).ConfigureAwait(false);
        source.BackupDatabase(destination);

        _logger.LogInformation("Database backup created in the backups folder.");
        return target;
    }

    private static async Task ApplyPragmasAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        // Write-ahead logging keeps UI reads fast while the monitor writes.
        SqliteCommand command = connection.CreateCommand();
        try
        {
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA foreign_keys = ON;
                PRAGMA busy_timeout = 5000;
                """;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            command.Dispose();
        }
    }

    private static async Task<int> ReadUserVersionAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is null or DBNull ? 0 : Convert.ToInt32(result, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task RunMigrationsAsync(SqliteConnection connection, int fromVersion, CancellationToken cancellationToken)
    {
        if (fromVersion >= Migrations.Count)
        {
            if (fromVersion > Migrations.Count)
            {
                _logger.LogWarning(
                    "Database schema version {Found} is newer than this build ({Supported}). Continuing read-only-safe.",
                    fromVersion,
                    Migrations.Count);
            }

            return;
        }

        for (int index = fromVersion; index < Migrations.Count; index++)
        {
            Migration migration = Migrations.All[index];
            Stopwatch stopwatch = Stopwatch.StartNew();

            await using SqliteTransaction transaction = (SqliteTransaction)
                await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);

            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = migration.Sql;

            try
            {
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                using SqliteCommand versionCommand = connection.CreateCommand();
                versionCommand.Transaction = transaction;
                versionCommand.CommandText = $"PRAGMA user_version = {migration.Version};";
                await versionCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Applied migration {Version} ({Name}) in {Elapsed} ms.",
                    migration.Version, migration.Name, stopwatch.ElapsedMilliseconds);
            }
            catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                _logger.LogError(ex, "Migration {Version} ({Name}) failed; database left at the previous version.",
                    migration.Version, migration.Name);
                throw;
            }
        }
    }

    /// <summary>Releases the initialisation lock.</summary>
    public void Dispose() => _initLock.Dispose();
}

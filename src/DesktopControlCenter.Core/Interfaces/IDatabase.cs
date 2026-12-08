namespace DesktopControlCenter.Core.Interfaces;

/// <summary>
/// Owns the SQLite database file and applies versioned schema migrations.
/// Implementations must be safe to call repeatedly and from several threads.
/// </summary>
/// <remarks>
/// The interface deliberately exposes no provider-specific type so that the
/// Core project stays free of database dependencies. Repositories, which live in
/// Infrastructure, open their own connections through <see cref="IDatabase"/>.
/// </remarks>
public interface IDatabase
{
    /// <summary>Full path of the database file.</summary>
    string DatabasePath { get; }

    /// <summary>Current schema version recorded in the database.</summary>
    int CurrentSchemaVersion { get; }

    /// <summary>Creates the database file, applies migrations and returns the schema version.</summary>
    /// <param name="cancellationToken">Cancels initialisation.</param>
    Task<int> InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>Copies the live database into the backups folder and returns the backup path.</summary>
    /// <param name="cancellationToken">Cancels the backup.</param>
    Task<string> BackupAsync(CancellationToken cancellationToken = default);
}

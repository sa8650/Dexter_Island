using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Data.Sqlite;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>SQLite implementation of <see cref="IPomodoroRepository"/>.</summary>
public sealed class PomodoroRepository : IPomodoroRepository
{
    private readonly SqliteDatabase _database;

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database owner.</param>
    public PomodoroRepository(SqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc />
    public async Task<PomodoroSnapshot?> GetAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT phase, remaining_seconds, completed_sessions, saved_at
            FROM pomodoro_state WHERE id = 1;
            """;

        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new PomodoroSnapshot
        {
            Phase = reader.GetString(0),
            RemainingSeconds = reader.GetInt32(1),
            CompletedSessions = reader.GetInt32(2),
            SavedAt = reader.GetDateTimeOffset(3),
        };
    }

    /// <inheritdoc />
    public async Task SaveAsync(PomodoroSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO pomodoro_state (id, phase, remaining_seconds, completed_sessions, saved_at)
            VALUES (1, $phase, $remaining, $sessions, $saved)
            ON CONFLICT (id) DO UPDATE SET
                phase = excluded.phase,
                remaining_seconds = excluded.remaining_seconds,
                completed_sessions = excluded.completed_sessions,
                saved_at = excluded.saved_at;
            """;
        command.With("$phase", snapshot.Phase)
               .With("$remaining", snapshot.RemainingSeconds)
               .With("$sessions", snapshot.CompletedSessions)
               .With("$saved", snapshot.SavedAt.ToDb());

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}

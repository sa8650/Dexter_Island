using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>SQLite implementation of <see cref="IClipboardRepository"/>.</summary>
public sealed class ClipboardRepository : IClipboardRepository
{
    private const string SelectColumns = "id, content, content_hash, is_pinned, captured_at";

    private readonly SqliteDatabase _database;
    private readonly ILogger<ClipboardRepository> _logger;

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database owner.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public ClipboardRepository(SqliteDatabase database, ILogger<ClipboardRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ClipboardEntry>> GetRecentAsync(int limit, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns} FROM clipboard_entries
            ORDER BY is_pinned DESC, captured_at DESC
            LIMIT $limit;
            """;
        command.With("$limit", Math.Clamp(limit, 1, 5_000));
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ClipboardEntry>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return await GetRecentAsync(limit, cancellationToken).ConfigureAwait(false);
        }

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns} FROM clipboard_entries
            WHERE instr(lower(content), lower($term)) > 0
            ORDER BY is_pinned DESC, captured_at DESC
            LIMIT $limit;
            """;
        command.With("$term", term.Trim()).With("$limit", Math.Clamp(limit, 1, 5_000));
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ClipboardEntry> AddAsync(ClipboardEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (string.IsNullOrEmpty(entry.ContentHash))
        {
            throw new ArgumentException("A clipboard entry requires a content hash.", nameof(entry));
        }

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();

        // Capturing the same text twice must not duplicate history; it refreshes
        // the timestamp of the existing row instead.
        command.CommandText = """
            INSERT INTO clipboard_entries (content, content_hash, is_pinned, captured_at)
            VALUES ($content, $hash, $pinned, $captured)
            ON CONFLICT (content_hash) DO UPDATE SET
                captured_at = excluded.captured_at,
                content = excluded.content
            RETURNING id;
            """;
        command.With("$content", entry.Content)
               .With("$hash", entry.ContentHash)
               .With("$pinned", entry.IsPinned ? 1 : 0)
               .With("$captured", entry.CapturedAt.ToDb());

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        entry.Id = Convert.ToInt64(id, System.Globalization.CultureInfo.InvariantCulture);
        _logger.LogDebug("Stored clipboard entry.");
        return entry;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM clipboard_entries WHERE id = $id;";
        command.With("$id", id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }

    /// <inheritdoc />
    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM clipboard_entries;";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Clipboard history cleared by the user.");
    }

    /// <inheritdoc />
    public async Task<int> TrimAsync(int keep, CancellationToken cancellationToken = default)
    {
        int limit = Math.Max(1, keep);

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM clipboard_entries
            WHERE is_pinned = 0
              AND id NOT IN (
                  SELECT id FROM clipboard_entries
                  WHERE is_pinned = 0
                  ORDER BY captured_at DESC
                  LIMIT $keep
              );
            """;
        command.With("$keep", limit);

        int removed = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (removed > 0)
        {
            _logger.LogInformation("Trimmed {Count} clipboard entries beyond the retention limit.", removed);
        }

        return removed;
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM clipboard_entries;";
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is null or DBNull ? 0 : Convert.ToInt32(result, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<IReadOnlyList<ClipboardEntry>> ReadAllAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        List<ClipboardEntry> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new ClipboardEntry
            {
                Id = reader.GetInt64(0),
                Content = reader.GetString(1),
                ContentHash = reader.GetString(2),
                IsPinned = reader.GetInt32(3) != 0,
                CapturedAt = reader.GetDateTimeOffset(4),
            });
        }

        return results;
    }
}

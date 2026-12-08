using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>SQLite implementation of <see cref="INoteRepository"/>.</summary>
public sealed class NoteRepository : INoteRepository
{
    private const string SelectColumns = "id, title, body, is_pinned, created_at, modified_at";

    private readonly SqliteDatabase _database;
    private readonly ILogger<NoteRepository> _logger;

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database owner.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public NoteRepository(SqliteDatabase database, ILogger<NoteRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM notes ORDER BY is_pinned DESC, modified_at DESC;";
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Note>> SearchAsync(string term, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return await GetAllAsync(cancellationToken).ConfigureAwait(false);
        }

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();

        // instr() performs a literal substring match, so user input is never
        // interpreted as a LIKE wildcard or an FTS expression.
        command.CommandText = $"""
            SELECT {SelectColumns} FROM notes
            WHERE instr(lower(title), lower($term)) > 0
               OR instr(lower(body), lower($term)) > 0
            ORDER BY is_pinned DESC, modified_at DESC;
            """;
        command.With("$term", term.Trim());

        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Note?> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM notes WHERE id = $id;";
        command.With("$id", id);

        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    /// <inheritdoc />
    public async Task<Note> CreateAsync(Note note, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(note);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (note.CreatedAt == default)
        {
            note.CreatedAt = now;
        }

        note.ModifiedAt = now;
        note.Title = (note.Title ?? string.Empty).Trim();
        note.Body ??= string.Empty;

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO notes (title, body, is_pinned, created_at, modified_at)
            VALUES ($title, $body, $pinned, $created, $modified)
            RETURNING id;
            """;
        command.With("$title", note.Title)
               .With("$body", note.Body)
               .With("$pinned", note.IsPinned ? 1 : 0)
               .With("$created", note.CreatedAt.ToDb())
               .With("$modified", note.ModifiedAt.ToDb());

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        note.Id = Convert.ToInt64(id, System.Globalization.CultureInfo.InvariantCulture);
        _logger.LogDebug("Created note.");
        return note;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(Note note, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(note);

        note.ModifiedAt = DateTimeOffset.UtcNow;
        note.Title = (note.Title ?? string.Empty).Trim();
        note.Body ??= string.Empty;

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE notes
               SET title = $title,
                   body = $body,
                   is_pinned = $pinned,
                   modified_at = $modified
             WHERE id = $id;
            """;
        command.With("$title", note.Title)
               .With("$body", note.Body)
               .With("$pinned", note.IsPinned ? 1 : 0)
               .With("$modified", note.ModifiedAt.ToDb())
               .With("$id", note.Id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM notes WHERE id = $id;";
        command.With("$id", id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }

    private static async Task<IReadOnlyList<Note>> ReadAllAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        List<Note> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(Map(reader));
        }

        return results;
    }

    private static Note Map(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Title = reader.GetString(1),
        Body = reader.GetString(2),
        IsPinned = reader.GetInt32(3) != 0,
        CreatedAt = reader.GetDateTimeOffset(4),
        ModifiedAt = reader.GetDateTimeOffset(5),
    };
}

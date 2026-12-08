using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>SQLite implementation of <see cref="ITaskRepository"/>.</summary>
public sealed class TaskRepository : ITaskRepository
{
    private const string SelectColumns = "id, title, notes, due_date, is_completed, created_at, updated_at";

    private readonly SqliteDatabase _database;
    private readonly ILogger<TaskRepository> _logger;

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database owner.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public TaskRepository(SqliteDatabase database, ILogger<TaskRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns} FROM tasks
            ORDER BY is_completed ASC, due_date IS NULL, due_date ASC, updated_at DESC;
            """;
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskItem>> SearchAsync(string term, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return await GetAllAsync(cancellationToken).ConfigureAwait(false);
        }

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns} FROM tasks
            WHERE instr(lower(title), lower($term)) > 0
               OR instr(lower(notes), lower($term)) > 0
            ORDER BY is_completed ASC, due_date IS NULL, due_date ASC, updated_at DESC;
            """;
        command.With("$term", term.Trim());
        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TaskItem> CreateAsync(TaskItem task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (task.CreatedAt == default)
        {
            task.CreatedAt = now;
        }

        task.UpdatedAt = now;
        task.Title = (task.Title ?? string.Empty).Trim();
        task.Notes ??= string.Empty;

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO tasks (title, notes, due_date, is_completed, created_at, updated_at)
            VALUES ($title, $notes, $due, $completed, $created, $updated)
            RETURNING id;
            """;
        command.With("$title", task.Title)
               .With("$notes", task.Notes)
               .With("$due", task.DueDate is null ? null : task.DueDate.Value.ToDb())
               .With("$completed", task.IsCompleted ? 1 : 0)
               .With("$created", task.CreatedAt.ToDb())
               .With("$updated", task.UpdatedAt.ToDb());

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        task.Id = Convert.ToInt64(id, System.Globalization.CultureInfo.InvariantCulture);
        _logger.LogDebug("Created task.");
        return task;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        task.UpdatedAt = DateTimeOffset.UtcNow;
        task.Title = (task.Title ?? string.Empty).Trim();
        task.Notes ??= string.Empty;

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE tasks
               SET title = $title,
                   notes = $notes,
                   due_date = $due,
                   is_completed = $completed,
                   updated_at = $updated
             WHERE id = $id;
            """;
        command.With("$title", task.Title)
               .With("$notes", task.Notes)
               .With("$due", task.DueDate is null ? null : task.DueDate.Value.ToDb())
               .With("$completed", task.IsCompleted ? 1 : 0)
               .With("$updated", task.UpdatedAt.ToDb())
               .With("$id", task.Id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM tasks WHERE id = $id;";
        command.With("$id", id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskItem>> GetByDueRangeAsync(
        DateTimeOffset from,
        DateTimeOffset until,
        CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SelectColumns} FROM tasks
            WHERE due_date IS NOT NULL
              AND due_date >= $from
              AND due_date <= $to
            ORDER BY due_date ASC;
            """;
        command.With("$from", from.ToDb()).With("$to", until.ToDb());

        return await ReadAllAsync(command, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<TaskItem>> ReadAllAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        List<TaskItem> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new TaskItem
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Notes = reader.GetString(2),
                DueDate = reader.GetNullableDateTimeOffset(3),
                IsCompleted = reader.GetInt32(4) != 0,
                CreatedAt = reader.GetDateTimeOffset(5),
                UpdatedAt = reader.GetDateTimeOffset(6),
            });
        }

        return results;
    }
}

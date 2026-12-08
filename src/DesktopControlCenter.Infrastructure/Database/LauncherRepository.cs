using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>SQLite implementation of <see cref="ILauncherRepository"/>.</summary>
public sealed class LauncherRepository : ILauncherRepository
{
    private readonly SqliteDatabase _database;
    private readonly ILogger<LauncherRepository> _logger;

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database owner.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public LauncherRepository(SqliteDatabase database, ILogger<LauncherRepository> logger)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LauncherItem>> GetFavoritesAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT item_id, name, target, kind FROM favorites ORDER BY added_at DESC;
            """;

        List<LauncherItem> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new LauncherItem
            {
                Id = reader.GetString(0),
                Name = reader.GetString(1),
                Target = reader.GetString(2),
                Kind = (LauncherItemKind)reader.GetInt32(3),
                IsFavorite = true,
                Source = "favorite",
            });
        }

        return results;
    }

    /// <inheritdoc />
    public async Task SetFavoriteAsync(LauncherItem item, bool isFavorite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();

        if (isFavorite)
        {
            command.CommandText = """
                INSERT INTO favorites (item_id, name, target, kind, added_at)
                VALUES ($id, $name, $target, $kind, $added)
                ON CONFLICT (item_id) DO UPDATE SET name = excluded.name, target = excluded.target;
                """;
            command.With("$id", item.Id)
                   .With("$name", item.Name)
                   .With("$target", item.Target)
                   .With("$kind", (int)item.Kind)
                   .With("$added", DateTimeOffset.UtcNow.ToDb());
        }
        else
        {
            command.CommandText = "DELETE FROM favorites WHERE item_id = $id;";
            command.With("$id", item.Id);
        }

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        item.IsFavorite = isFavorite;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LauncherItem>> GetRecentAsync(int limit, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT item_id, name, target, kind, use_count, last_used_at
            FROM recent_items
            ORDER BY last_used_at DESC
            LIMIT $limit;
            """;
        command.With("$limit", Math.Clamp(limit, 1, 200));

        List<LauncherItem> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new LauncherItem
            {
                Id = reader.GetString(0),
                Name = reader.GetString(1),
                Target = reader.GetString(2),
                Kind = (LauncherItemKind)reader.GetInt32(3),
                UseCount = reader.GetInt32(4),
                LastUsedAt = reader.GetDateTimeOffset(5),
                Source = "recent",
            });
        }

        return results;
    }

    /// <inheritdoc />
    public async Task RecordLaunchAsync(LauncherItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO recent_items (item_id, name, target, kind, use_count, last_used_at)
            VALUES ($id, $name, $target, $kind, 1, $used)
            ON CONFLICT (item_id) DO UPDATE SET
                name = excluded.name,
                target = excluded.target,
                use_count = recent_items.use_count + 1,
                last_used_at = excluded.last_used_at;
            """;
        command.With("$id", item.Id)
               .With("$name", item.Name)
               .With("$target", item.Target)
               .With("$kind", (int)item.Kind)
               .With("$used", DateTimeOffset.UtcNow.ToDb());

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogDebug("Recorded a launcher launch.");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CustomShortcut>> GetCustomShortcutsAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, target, kind, arguments FROM custom_shortcuts ORDER BY name COLLATE NOCASE;";

        List<CustomShortcut> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new CustomShortcut
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Target = reader.GetString(2),
                Kind = (LauncherItemKind)reader.GetInt32(3),
                Arguments = await reader.IsDBNullAsync(4, cancellationToken).ConfigureAwait(false)
                    ? null
                    : reader.GetString(4),
            });
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<CustomShortcut> AddCustomShortcutAsync(CustomShortcut shortcut, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shortcut);

        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO custom_shortcuts (name, target, kind, arguments)
            VALUES ($name, $target, $kind, $arguments)
            RETURNING id;
            """;
        command.With("$name", shortcut.Name)
               .With("$target", shortcut.Target)
               .With("$kind", (int)shortcut.Kind)
               .With("$arguments", shortcut.Arguments);

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        shortcut.Id = Convert.ToInt64(id, System.Globalization.CultureInfo.InvariantCulture);
        return shortcut;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteCustomShortcutAsync(long id, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await _database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM custom_shortcuts WHERE id = $id;";
        command.With("$id", id);

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected > 0;
    }
}

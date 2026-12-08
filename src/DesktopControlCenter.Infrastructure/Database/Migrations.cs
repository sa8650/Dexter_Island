namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>A single ordered schema change.</summary>
/// <param name="Version">Resulting <c>PRAGMA user_version</c>.</param>
/// <param name="Name">Short description used in logs.</param>
/// <param name="Sql">Idempotent DDL executed inside a transaction.</param>
public sealed record Migration(int Version, string Name, string Sql);

/// <summary>
/// The ordered migration list. Append new migrations; never edit an existing
/// one, because users may already have that version applied.
/// </summary>
public static class Migrations
{
    /// <summary>Number of migrations defined in this build.</summary>
    public static int Count => All.Count;

    /// <summary>All migrations known to this build, in ascending version order.</summary>
    public static IReadOnlyList<Migration> All { get; } =
    [
        new Migration(1, "initial-schema", """
            CREATE TABLE IF NOT EXISTS notes (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                title       TEXT    NOT NULL DEFAULT '',
                body        TEXT    NOT NULL DEFAULT '',
                is_pinned   INTEGER NOT NULL DEFAULT 0,
                created_at  TEXT    NOT NULL,
                modified_at TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_notes_modified ON notes (modified_at DESC);

            CREATE TABLE IF NOT EXISTS tasks (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                title        TEXT    NOT NULL,
                notes        TEXT    NOT NULL DEFAULT '',
                due_date     TEXT    NULL,
                is_completed INTEGER NOT NULL DEFAULT 0,
                created_at   TEXT    NOT NULL,
                updated_at   TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_tasks_completed ON tasks (is_completed, due_date);

            CREATE TABLE IF NOT EXISTS clipboard_entries (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                content      TEXT    NOT NULL,
                content_hash TEXT    NOT NULL,
                is_pinned    INTEGER NOT NULL DEFAULT 0,
                captured_at  TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_clipboard_captured ON clipboard_entries (captured_at DESC);
            CREATE UNIQUE INDEX IF NOT EXISTS ux_clipboard_hash ON clipboard_entries (content_hash);

            CREATE TABLE IF NOT EXISTS favorites (
                item_id     TEXT    PRIMARY KEY,
                name        TEXT    NOT NULL,
                target      TEXT    NOT NULL,
                kind        INTEGER NOT NULL,
                added_at    TEXT    NOT NULL
            );

            CREATE TABLE IF NOT EXISTS recent_items (
                item_id      TEXT    PRIMARY KEY,
                name         TEXT    NOT NULL,
                target       TEXT    NOT NULL,
                kind         INTEGER NOT NULL,
                use_count    INTEGER NOT NULL DEFAULT 0,
                last_used_at TEXT    NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_recent_last_used ON recent_items (last_used_at DESC);

            CREATE TABLE IF NOT EXISTS custom_shortcuts (
                id        INTEGER PRIMARY KEY AUTOINCREMENT,
                name      TEXT    NOT NULL,
                target    TEXT    NOT NULL,
                kind      INTEGER NOT NULL,
                arguments TEXT    NULL
            );

            CREATE TABLE IF NOT EXISTS pomodoro_state (
                id                INTEGER PRIMARY KEY CHECK (id = 1),
                phase             TEXT    NOT NULL DEFAULT 'Focus',
                remaining_seconds INTEGER NOT NULL DEFAULT 1500,
                completed_sessions INTEGER NOT NULL DEFAULT 0,
                saved_at          TEXT    NOT NULL
            );

            CREATE TABLE IF NOT EXISTS schema_migrations (
                version    INTEGER PRIMARY KEY,
                name       TEXT NOT NULL,
                applied_at TEXT NOT NULL
            );
            """),
        new Migration(2, "notes-full-text", """
            CREATE VIRTUAL TABLE IF NOT EXISTS notes_fts USING fts5 (
                title,
                body,
                content='notes',
                content_rowid='id'
            );

            CREATE TRIGGER IF NOT EXISTS notes_fts_ai AFTER INSERT ON notes BEGIN
                INSERT INTO notes_fts (rowid, title, body) VALUES (new.id, new.title, new.body);
            END;

            CREATE TRIGGER IF NOT EXISTS notes_fts_ad AFTER DELETE ON notes BEGIN
                INSERT INTO notes_fts (notes_fts, rowid, title, body) VALUES ('delete', old.id, old.title, old.body);
            END;

            CREATE TRIGGER IF NOT EXISTS notes_fts_au AFTER UPDATE ON notes BEGIN
                INSERT INTO notes_fts (notes_fts, rowid, title, body) VALUES ('delete', old.id, old.title, old.body);
                INSERT INTO notes_fts (rowid, title, body) VALUES (new.id, new.title, new.body);
            END;

            INSERT INTO notes_fts (rowid, title, body) SELECT id, title, body FROM notes;
            """),
    ];
}

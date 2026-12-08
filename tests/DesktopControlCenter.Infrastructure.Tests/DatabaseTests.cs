using System.IO;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Infrastructure.Database;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DesktopControlCenter.Infrastructure.Tests;

/// <summary>
/// End-to-end SQLite tests: creation, migrations, CRUD, reopening and failure
/// behaviour. Each test owns a private temporary folder.
/// </summary>
public sealed class DatabaseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dcc-db-" + Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;

    public DatabaseTests() => _paths = new AppPaths(_root);

    private SqliteDatabase CreateDatabase() =>
        new(_paths, NullLogger<SqliteDatabase>.Instance);

    [Fact]
    public async Task InitializeAsync_CreatesFileAndMigrations()
    {
        using SqliteDatabase database = CreateDatabase();

        int version = await database.InitializeAsync();

        Assert.True(File.Exists(_paths.DatabaseFile));
        Assert.Equal(SqliteDatabase.TargetSchemaVersion, version);
        Assert.True(version >= 2);
    }

    [Fact]
    public async Task InitializeAsync_IsIdempotent()
    {
        using SqliteDatabase database = CreateDatabase();

        int first = await database.InitializeAsync();
        int second = await database.InitializeAsync();

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Reopening_PreservesData()
    {
        using (SqliteDatabase first = CreateDatabase())
        {
            await first.InitializeAsync();
            NoteRepository repository = new(first, NullLogger<NoteRepository>.Instance);
            await repository.CreateAsync(new Note { Title = "Persisted", Body = "body" });
        }

        using SqliteDatabase second = CreateDatabase();
        await second.InitializeAsync();
        NoteRepository reopened = new(second, NullLogger<NoteRepository>.Instance);

        IReadOnlyList<Note> notes = await reopened.GetAllAsync();

        Assert.Single(notes);
        Assert.Equal("Persisted", notes[0].Title);
    }

    [Fact]
    public async Task Notes_CrudRoundTrip()
    {
        using SqliteDatabase database = CreateDatabase();
        NoteRepository repository = new(database, NullLogger<NoteRepository>.Instance);

        Note created = await repository.CreateAsync(new Note { Title = "First", Body = "alpha beta" });
        Assert.NotEqual(0, created.Id);

        created.Body = "gamma delta";
        Assert.True(await repository.UpdateAsync(created));

        Note? reloaded = await repository.GetAsync(created.Id);
        Assert.NotNull(reloaded);
        Assert.Equal("gamma delta", reloaded!.Body);

        Assert.Single(await repository.SearchAsync("delta"));
        Assert.Empty(await repository.SearchAsync("nothing-matches"));

        Assert.True(await repository.DeleteAsync(created.Id));
        Assert.Null(await repository.GetAsync(created.Id));
    }

    [Fact]
    public async Task Notes_SearchTreatsSqlMetacharactersLiterally()
    {
        using SqliteDatabase database = CreateDatabase();
        NoteRepository repository = new(database, NullLogger<NoteRepository>.Instance);
        await repository.CreateAsync(new Note { Title = "100% done", Body = "percent" });
        await repository.CreateAsync(new Note { Title = "Other", Body = "unrelated" });

        IReadOnlyList<Note> matches = await repository.SearchAsync("%");

        Assert.Single(matches);
        Assert.Equal("100% done", matches[0].Title);
    }

    [Fact]
    public async Task Tasks_FilterByDueRange()
    {
        using SqliteDatabase database = CreateDatabase();
        TaskRepository repository = new(database, NullLogger<TaskRepository>.Instance);

        DateTimeOffset today = DateTimeOffset.Now;
        await repository.CreateAsync(new TaskItem { Title = "Today", DueDate = today });
        await repository.CreateAsync(new TaskItem { Title = "Next month", DueDate = today.AddMonths(1) });
        await repository.CreateAsync(new TaskItem { Title = "No date" });

        IReadOnlyList<TaskItem> inRange = await repository.GetByDueRangeAsync(
            today.AddDays(-1), today.AddDays(1));

        Assert.Single(inRange);
        Assert.Equal("Today", inRange[0].Title);
    }

    [Fact]
    public async Task Tasks_CompletionRoundTrip()
    {
        using SqliteDatabase database = CreateDatabase();
        TaskRepository repository = new(database, NullLogger<TaskRepository>.Instance);

        TaskItem task = await repository.CreateAsync(new TaskItem { Title = "Do it" });
        task.IsCompleted = true;
        await repository.UpdateAsync(task);

        IReadOnlyList<TaskItem> all = await repository.GetAllAsync();
        Assert.True(all[0].IsCompleted);
    }

    [Fact]
    public async Task Clipboard_DuplicateContentIsUpdatedNotDuplicated()
    {
        using SqliteDatabase database = CreateDatabase();
        ClipboardRepository repository = new(database, NullLogger<ClipboardRepository>.Instance);

        string hash = ContentHasher.Sha256Hex("same text");
        await repository.AddAsync(new ClipboardEntry { Content = "same text", ContentHash = hash });
        await repository.AddAsync(new ClipboardEntry { Content = "same text", ContentHash = hash });

        Assert.Equal(1, await repository.CountAsync());
    }

    [Fact]
    public async Task Clipboard_TrimKeepsPinnedEntries()
    {
        using SqliteDatabase database = CreateDatabase();
        ClipboardRepository repository = new(database, NullLogger<ClipboardRepository>.Instance);

        for (int i = 0; i < 6; i++)
        {
            string content = $"entry-{i}";
            await repository.AddAsync(new ClipboardEntry
            {
                Content = content,
                ContentHash = ContentHasher.Sha256Hex(content),
                CapturedAt = DateTimeOffset.UtcNow.AddSeconds(i),
            });
        }

        await repository.AddAsync(new ClipboardEntry
        {
            Content = "pinned",
            ContentHash = ContentHasher.Sha256Hex("pinned"),
            IsPinned = true,
        });

        await repository.TrimAsync(2);

        IReadOnlyList<ClipboardEntry> remaining = await repository.GetRecentAsync(100);
        Assert.Contains(remaining, e => e.Content == "pinned");
        Assert.Equal(3, remaining.Count);
    }

    [Fact]
    public async Task Clipboard_ClearAllRemovesEverything()
    {
        using SqliteDatabase database = CreateDatabase();
        ClipboardRepository repository = new(database, NullLogger<ClipboardRepository>.Instance);
        await repository.AddAsync(new ClipboardEntry { Content = "a", ContentHash = ContentHasher.Sha256Hex("a") });

        await repository.ClearAllAsync();

        Assert.Equal(0, await repository.CountAsync());
    }

    [Fact]
    public async Task Launcher_FavoritesAndRecents()
    {
        using SqliteDatabase database = CreateDatabase();
        LauncherRepository repository = new(database, NullLogger<LauncherRepository>.Instance);
        LauncherItem item = new()
        {
            Id = "C:\\TOOLS\\APP.EXE",
            Name = "App",
            Target = @"C:\Tools\app.exe",
            Kind = LauncherItemKind.Application,
        };

        await repository.SetFavoriteAsync(item, true);
        IReadOnlyList<LauncherItem> favorites = await repository.GetFavoritesAsync();
        Assert.Single(favorites);

        await repository.RecordLaunchAsync(item);
        await repository.RecordLaunchAsync(item);
        IReadOnlyList<LauncherItem> recents = await repository.GetRecentAsync(10);
        Assert.Single(recents);
        Assert.Equal(2, recents[0].UseCount);

        await repository.SetFavoriteAsync(item, false);
        Assert.Empty(await repository.GetFavoritesAsync());
    }

    [Fact]
    public async Task Pomodoro_SnapshotRoundTrip()
    {
        using SqliteDatabase database = CreateDatabase();
        PomodoroRepository repository = new(database);

        Assert.Null(await repository.GetAsync());

        await repository.SaveAsync(new PomodoroSnapshot
        {
            Phase = "ShortBreak",
            RemainingSeconds = 123,
            CompletedSessions = 2,
        });

        PomodoroSnapshot? snapshot = await repository.GetAsync();
        Assert.NotNull(snapshot);
        Assert.Equal("ShortBreak", snapshot!.Phase);
        Assert.Equal(123, snapshot.RemainingSeconds);
        Assert.Equal(2, snapshot.CompletedSessions);
    }

    [Fact]
    public async Task OpenConnection_FailsOnCorruptFile()
    {
        Directory.CreateDirectory(_paths.DatabaseFolder);
        await File.WriteAllTextAsync(_paths.DatabaseFile, "this is definitely not a sqlite database");

        using SqliteDatabase database = CreateDatabase();

        await Assert.ThrowsAnyAsync<Exception>(() => database.InitializeAsync());
    }

    [Fact]
    public async Task BackupAsync_ProducesReadableCopy()
    {
        using SqliteDatabase database = CreateDatabase();
        await database.InitializeAsync();
        NoteRepository repository = new(database, NullLogger<NoteRepository>.Instance);
        await repository.CreateAsync(new Note { Title = "Backup me" });

        string backupPath = await database.BackupAsync();

        Assert.True(File.Exists(backupPath));

        AppPaths backupPaths = new(Path.Combine(_root, "restored"));
        Directory.CreateDirectory(backupPaths.DatabaseFolder);
        File.Copy(backupPath, backupPaths.DatabaseFile, overwrite: true);

        using SqliteDatabase restored = new(backupPaths, NullLogger<SqliteDatabase>.Instance);
        await restored.InitializeAsync();
        NoteRepository restoredRepository = new(restored, NullLogger<NoteRepository>.Instance);

        Assert.Single(await restoredRepository.GetAllAsync());
    }

    /// <summary>Removes the per-test temporary folder.</summary>
    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
                // A pooled connection may still hold the file on Windows.
            }
        }
    }
}

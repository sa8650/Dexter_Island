using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Interfaces;

/// <summary>Persistence for notes.</summary>
public interface INoteRepository
{
    /// <summary>Returns notes, newest-modified first.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns notes whose title or body contain <paramref name="term"/>.</summary>
    /// <param name="term">Search text. Blank returns every note.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<Note>> SearchAsync(string term, CancellationToken cancellationToken = default);

    /// <summary>Loads one note, or null when it does not exist.</summary>
    /// <param name="id">Note identity.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<Note?> GetAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>Inserts a new note and returns the stored row.</summary>
    /// <param name="note">Note to insert.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<Note> CreateAsync(Note note, CancellationToken cancellationToken = default);

    /// <summary>Updates an existing note.</summary>
    /// <param name="note">Note carrying the new values.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> UpdateAsync(Note note, CancellationToken cancellationToken = default);

    /// <summary>Deletes a note.</summary>
    /// <param name="id">Note identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default);
}

/// <summary>Persistence for tasks.</summary>
public interface ITaskRepository
{
    /// <summary>Returns every task, incomplete first, then by due date.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<TaskItem>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns tasks whose title or notes match <paramref name="term"/>.</summary>
    /// <param name="term">Search text.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<TaskItem>> SearchAsync(string term, CancellationToken cancellationToken = default);

    /// <summary>Inserts a task.</summary>
    /// <param name="task">Task to insert.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<TaskItem> CreateAsync(TaskItem task, CancellationToken cancellationToken = default);

    /// <summary>Updates a task.</summary>
    /// <param name="task">Task carrying the new values.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken = default);

    /// <summary>Deletes a task.</summary>
    /// <param name="id">Task identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>Returns tasks with a due date inside the inclusive date range.</summary>
    /// <param name="from">Start date (inclusive).</param>
    /// <param name="until">End date (inclusive).</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<TaskItem>> GetByDueRangeAsync(DateTimeOffset from, DateTimeOffset until, CancellationToken cancellationToken = default);
}

/// <summary>Persistence for clipboard history.</summary>
public interface IClipboardRepository
{
    /// <summary>Returns the most recent entries, newest first.</summary>
    /// <param name="limit">Maximum rows.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<ClipboardEntry>> GetRecentAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>Searches history by substring.</summary>
    /// <param name="term">Search text.</param>
    /// <param name="limit">Maximum rows.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<ClipboardEntry>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default);

    /// <summary>Inserts an entry, replacing an existing identical entry.</summary>
    /// <param name="entry">Entry to store.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<ClipboardEntry> AddAsync(ClipboardEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Deletes one entry.</summary>
    /// <param name="id">Entry identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>Deletes every entry, including pinned ones.</summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task ClearAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes the oldest unpinned entries beyond <paramref name="keep"/>.</summary>
    /// <param name="keep">Number of unpinned entries to retain.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<int> TrimAsync(int keep, CancellationToken cancellationToken = default);

    /// <summary>Total number of stored entries.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<int> CountAsync(CancellationToken cancellationToken = default);
}

/// <summary>Persistence for launcher favourites, recents and custom shortcuts.</summary>
public interface ILauncherRepository
{
    /// <summary>Loads favourite launcher items.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<LauncherItem>> GetFavoritesAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds or removes a favourite.</summary>
    /// <param name="item">Item to toggle.</param>
    /// <param name="isFavorite">Desired state.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task SetFavoriteAsync(LauncherItem item, bool isFavorite, CancellationToken cancellationToken = default);

    /// <summary>Loads recently launched items.</summary>
    /// <param name="limit">Maximum rows.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<LauncherItem>> GetRecentAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>Records a launch.</summary>
    /// <param name="item">Item that was launched.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task RecordLaunchAsync(LauncherItem item, CancellationToken cancellationToken = default);

    /// <summary>Loads custom shortcuts.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<CustomShortcut>> GetCustomShortcutsAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a custom shortcut.</summary>
    /// <param name="shortcut">Shortcut to add.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<CustomShortcut> AddCustomShortcutAsync(CustomShortcut shortcut, CancellationToken cancellationToken = default);

    /// <summary>Deletes a custom shortcut.</summary>
    /// <param name="id">Shortcut identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task<bool> DeleteCustomShortcutAsync(long id, CancellationToken cancellationToken = default);
}

/// <summary>Persistence for the Pomodoro snapshot.</summary>
public interface IPomodoroRepository
{
    /// <summary>Loads the last snapshot, or null.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<PomodoroSnapshot?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores the current snapshot.</summary>
    /// <param name="snapshot">Snapshot to store.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task SaveAsync(PomodoroSnapshot snapshot, CancellationToken cancellationToken = default);
}

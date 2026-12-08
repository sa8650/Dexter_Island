using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.Productivity.Tasks;

/// <summary>Which subset of tasks a view should show.</summary>
public enum TaskFilter
{
    /// <summary>Incomplete only.</summary>
    Pending = 0,

    /// <summary>Completed only.</summary>
    Completed = 1,

    /// <summary>Everything.</summary>
    All = 2,
}

/// <summary>Task rules: validation, filtering, completion and due-date handling.</summary>
public sealed class TaskService
{
    /// <summary>Maximum accepted task title length.</summary>
    public const int MaxTitleLength = 200;

    private readonly ITaskRepository _repository;
    private readonly ILogger<TaskService> _logger;

    /// <summary>Creates the service.</summary>
    /// <param name="repository">Task persistence.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public TaskService(ITaskRepository repository, ILogger<TaskService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Loads every task.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<TaskItem>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    /// <summary>Searches tasks by title or notes.</summary>
    /// <param name="term">Search text.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<TaskItem>> SearchAsync(string term, CancellationToken cancellationToken = default) =>
        _repository.SearchAsync(term, cancellationToken);

    /// <summary>
    /// Applies a status filter and an optional search term to a task list in
    /// memory. Used by the view model so typing stays responsive.
    /// </summary>
    /// <param name="tasks">Source tasks.</param>
    /// <param name="filter">Status filter.</param>
    /// <param name="search">Optional search text.</param>
    public static IReadOnlyList<TaskItem> ApplyFilter(
        IEnumerable<TaskItem> tasks,
        TaskFilter filter,
        string? search = null)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        IEnumerable<TaskItem> filtered = filter switch
        {
            TaskFilter.Pending => tasks.Where(t => !t.IsCompleted),
            TaskFilter.Completed => tasks.Where(t => t.IsCompleted),
            _ => tasks,
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            filtered = filtered.Where(t =>
                t.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.Notes.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return filtered
            .OrderBy(t => t.IsCompleted)
            .ThenBy(t => t.DueDate is null)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.UpdatedAt)
            .ToList();
    }

    /// <summary>Creates a validated task.</summary>
    /// <param name="title">Task title.</param>
    /// <param name="dueDate">Optional due date.</param>
    /// <param name="notes">Optional notes.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<TaskItem>> CreateAsync(
        string title,
        DateTimeOffset? dueDate = null,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        OperationResult<bool> validation = ValidateTitle(title);
        if (!validation.IsSuccess)
        {
            return OperationResult.Failure<TaskItem>(validation.Error!);
        }

        TaskItem task = new()
        {
            Title = title.Trim(),
            Notes = notes?.Trim() ?? string.Empty,
            DueDate = NormalizeDueDate(dueDate),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        TaskItem created = await _repository.CreateAsync(task, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Created a task.");
        return OperationResult.Success(created);
    }

    /// <summary>Updates a task after validation.</summary>
    /// <param name="task">Task to update.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<bool>> UpdateAsync(TaskItem task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        OperationResult<bool> validation = ValidateTitle(task.Title);
        if (!validation.IsSuccess)
        {
            return validation;
        }

        task.Title = task.Title.Trim();
        task.DueDate = NormalizeDueDate(task.DueDate);

        bool updated = await _repository.UpdateAsync(task, cancellationToken).ConfigureAwait(false);
        return updated ? OperationResult.Ok() : OperationResult.Fail("The task no longer exists.");
    }

    /// <summary>Toggles completion state.</summary>
    /// <param name="task">Task to toggle.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<OperationResult<bool>> ToggleCompletedAsync(TaskItem task, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        task.IsCompleted = !task.IsCompleted;
        return await UpdateAsync(task, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes a task.</summary>
    /// <param name="id">Task identity.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        bool deleted = await _repository.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        if (deleted)
        {
            _logger.LogInformation("Deleted a task.");
        }

        return deleted;
    }

    /// <summary>Loads tasks whose due date falls inside the given month.</summary>
    /// <param name="year">Calendar year.</param>
    /// <param name="month">Calendar month, 1..12.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    public Task<IReadOnlyList<TaskItem>> GetForMonthAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        DateTimeOffset start = new(year, month, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset end = start.AddMonths(1).AddSeconds(-1);
        return _repository.GetByDueRangeAsync(start.ToLocalTime(), end.ToLocalTime(), cancellationToken);
    }

    /// <summary>Validates a task title.</summary>
    /// <param name="title">Candidate title.</param>
    public static OperationResult<bool> ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return OperationResult.Fail("A task needs a title.");
        }

        if (title.Trim().Length > MaxTitleLength)
        {
            return OperationResult.Fail($"A task title cannot exceed {MaxTitleLength} characters.");
        }

        return OperationResult.Ok();
    }

    /// <summary>Normalises a due date to local midnight so day comparisons are stable.</summary>
    /// <param name="dueDate">Candidate due date.</param>
    public static DateTimeOffset? NormalizeDueDate(DateTimeOffset? dueDate) =>
        dueDate is null
            ? null
            : new DateTimeOffset(dueDate.Value.LocalDateTime.Date, TimeZoneInfo.Local.GetUtcOffset(dueDate.Value.LocalDateTime));
}

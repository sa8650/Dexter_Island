namespace DesktopControlCenter.Core.Models;

/// <summary>A locally stored task, optionally with a due date.</summary>
public sealed class TaskItem
{
    /// <summary>Database identity. Zero means "not yet persisted".</summary>
    public long Id { get; set; }

    /// <summary>Task description.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional longer description.</summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>Optional due date. Stored as a UTC-midnight date.</summary>
    public DateTimeOffset? DueDate { get; set; }

    /// <summary>True when the task has been completed.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>UTC timestamp of the last change.</summary>
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>True when the task is incomplete and its due date has passed.</summary>
    public bool IsOverdue =>
        !IsCompleted && DueDate is { } due && due.Date < DateTimeOffset.UtcNow.Date;
}

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Calendar;
using DesktopControlCenter.Productivity.Tasks;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.App.ViewModels.Destinations;

/// <summary>Tasks list with filters, due dates and an integrated local month view.</summary>
public sealed partial class TasksViewModel : ViewModels.ViewModelBase
{
    private readonly TaskService _tasks;

    /// <summary>Creates the tasks view model.</summary>
    /// <param name="tasks">Task service.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public TasksViewModel(TaskService tasks, ILogger<TasksViewModel> logger)
        : base(logger)
    {
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        _calendarYear = today.Year;
        _calendarMonth = today.Month;
        _selectedDate = today;
    }

    /// <summary>Filtered task rows.</summary>
    public ObservableCollection<TaskItem> Tasks { get; } = [];

    /// <summary>Calendar cells for the visible month.</summary>
    public ObservableCollection<CalendarDay> CalendarDays { get; } = [];

    /// <summary>Weekday headers above the calendar grid.</summary>
    public ObservableCollection<string> WeekdayHeaders { get; } = [];

    /// <summary>Current filter.</summary>
    public TaskFilter Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                OnPropertyChanged(nameof(IsPendingFilter));
                OnPropertyChanged(nameof(IsCompletedFilter));
                OnPropertyChanged(nameof(IsAllFilter));
                ApplyFilter();
            }
        }
    }

    private TaskFilter _filter = TaskFilter.Pending;

    /// <summary>True when the pending filter is active.</summary>
    public bool IsPendingFilter => Filter == TaskFilter.Pending;

    /// <summary>True when the completed filter is active.</summary>
    public bool IsCompletedFilter => Filter == TaskFilter.Completed;

    /// <summary>True when the all filter is active.</summary>
    public bool IsAllFilter => Filter == TaskFilter.All;

    /// <summary>Search text.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    private string _searchText = string.Empty;

    /// <summary>Title of the task being added.</summary>
    public string NewTaskTitle
    {
        get => _newTaskTitle;
        set => SetProperty(ref _newTaskTitle, value);
    }

    private string _newTaskTitle = string.Empty;

    /// <summary>Due date of the task being added.</summary>
    public DateTime? NewTaskDueDate
    {
        get => _newTaskDueDate;
        set => SetProperty(ref _newTaskDueDate, value);
    }

    private DateTime? _newTaskDueDate;

    /// <summary>Caption of the visible calendar month.</summary>
    public string CalendarCaption => CalendarMonth.Caption(_calendarYear, _calendarMonth);

    /// <summary>True when the filtered list is empty.</summary>
    public bool HasNoTasks => Tasks.Count == 0;

    /// <summary>Summary such as <c>3 of 8 tasks</c>.</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    private string _summaryText = "No tasks yet";

    /// <summary>Date currently highlighted in the calendar.</summary>
    public DateOnly SelectedDate
    {
        get => _selectedDate;
        private set
        {
            if (SetProperty(ref _selectedDate, value))
            {
                OnPropertyChanged(nameof(SelectedDateText));
            }
        }
    }

    private DateOnly _selectedDate;

    /// <summary>Long description of the selected day.</summary>
    public string SelectedDateText =>
        SelectedDate.ToString("dddd, d MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture);

    private int _calendarYear;
    private int _calendarMonth;
    private List<TaskItem> _allTasks = [];

    /// <inheritdoc />
    public override async Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        WeekdayHeaders.Clear();
        foreach (string header in CalendarMonth.WeekdayHeaders())
        {
            WeekdayHeaders.Add(header);
        }

        await ReloadAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Reloads tasks and rebuilds the calendar.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    [RelayCommand]
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        await RunGuardedAsync(
            async ct =>
            {
                _allTasks = [.. await _tasks.GetAllAsync(ct).ConfigureAwait(true)];
                ApplyFilter();
                RebuildCalendar();
            },
            "Tasks could not be loaded.",
            cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Adds the task described by the add form.</summary>
    [RelayCommand]
    private async Task AddTask()
    {
        DateTimeOffset? due = NewTaskDueDate is { } date
            ? new DateTimeOffset(date.Date, TimeZoneInfo.Local.GetUtcOffset(date.Date))
            : null;

        await RunGuardedAsync(
            async ct =>
            {
                OperationResult<TaskItem> result = await _tasks.CreateAsync(NewTaskTitle, due, null, ct).ConfigureAwait(true);
                if (!result.IsSuccess)
                {
                    ErrorMessage = result.Error;
                    return;
                }

                NewTaskTitle = string.Empty;
                NewTaskDueDate = null;
                await ReloadAsync(ct).ConfigureAwait(true);
            },
            "The task could not be added.").ConfigureAwait(true);
    }

    /// <summary>Toggles completion of a task.</summary>
    /// <param name="task">Task to toggle.</param>
    [RelayCommand]
    private async Task ToggleTask(TaskItem? task)
    {
        if (task is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                OperationResult<bool> result = await _tasks.ToggleCompletedAsync(task, ct).ConfigureAwait(true);
                if (!result.IsSuccess)
                {
                    ErrorMessage = result.Error;
                    return;
                }

                await ReloadAsync(ct).ConfigureAwait(true);
            },
            "The task could not be updated.").ConfigureAwait(true);
    }

    /// <summary>Deletes a task.</summary>
    /// <param name="task">Task to delete.</param>
    [RelayCommand]
    private async Task DeleteTask(TaskItem? task)
    {
        if (task is null)
        {
            return;
        }

        await RunGuardedAsync(
            async ct =>
            {
                await _tasks.DeleteAsync(task.Id, ct).ConfigureAwait(true);
                await ReloadAsync(ct).ConfigureAwait(true);
                StatusMessage = "Task deleted";
            },
            "The task could not be deleted.").ConfigureAwait(true);
    }

    /// <summary>Selects a filter.</summary>
    /// <param name="filter">Filter to apply.</param>
    [RelayCommand]
    private void SetFilter(TaskFilter filter) => Filter = filter;

    /// <summary>Moves the calendar one month back.</summary>
    [RelayCommand]
    private void PreviousMonth()
    {
        (_calendarYear, _calendarMonth) = CalendarMonth.Shift(_calendarYear, _calendarMonth, -1);
        OnPropertyChanged(nameof(CalendarCaption));
        RebuildCalendar();
    }

    /// <summary>Moves the calendar one month forward.</summary>
    [RelayCommand]
    private void NextMonth()
    {
        (_calendarYear, _calendarMonth) = CalendarMonth.Shift(_calendarYear, _calendarMonth, 1);
        OnPropertyChanged(nameof(CalendarCaption));
        RebuildCalendar();
    }

    /// <summary>Jumps back to today.</summary>
    [RelayCommand]
    private void Today()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        _calendarYear = today.Year;
        _calendarMonth = today.Month;
        SelectedDate = today;
        OnPropertyChanged(nameof(CalendarCaption));
        RebuildCalendar();
    }

    /// <summary>Highlights a day in the calendar grid.</summary>
    /// <param name="day">Day to select.</param>
    [RelayCommand]
    private void SelectDay(CalendarDay? day)
    {
        if (day is null)
        {
            return;
        }

        SelectedDate = day.Date;
        NewTaskDueDate = day.Date.ToDateTime(TimeOnly.MinValue);

        if (day.Date.Month != _calendarMonth || day.Date.Year != _calendarYear)
        {
            _calendarYear = day.Date.Year;
            _calendarMonth = day.Date.Month;
            OnPropertyChanged(nameof(CalendarCaption));
            RebuildCalendar();
        }
    }

    private void ApplyFilter()
    {
        IReadOnlyList<TaskItem> filtered = TaskService.ApplyFilter(_allTasks, Filter, SearchText);

        Tasks.Clear();
        foreach (TaskItem task in filtered)
        {
            Tasks.Add(task);
        }

        int open = _allTasks.Count(t => !t.IsCompleted);
        SummaryText = _allTasks.Count == 0
            ? "No tasks yet"
            : $"{open} open · {_allTasks.Count - open} done";

        OnPropertyChanged(nameof(HasNoTasks));
    }

    private void RebuildCalendar()
    {
        IEnumerable<DateOnly> dueDates = _allTasks
            .Where(t => t.DueDate is not null)
            .Select(t => DateOnly.FromDateTime(t.DueDate!.Value.LocalDateTime));

        IReadOnlyList<CalendarDay> cells = CalendarMonth.Build(
            _calendarYear, _calendarMonth, DateOnly.FromDateTime(DateTime.Now), dueDates);

        CalendarDays.Clear();
        foreach (CalendarDay cell in cells)
        {
            CalendarDays.Add(cell);
        }
    }
}

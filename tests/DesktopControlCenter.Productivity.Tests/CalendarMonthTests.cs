using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Calendar;
using DesktopControlCenter.Productivity.Tasks;
using Xunit;

namespace DesktopControlCenter.Productivity.Tests;

/// <summary>Month grid, navigation and task filtering.</summary>
public sealed class CalendarMonthTests
{
    [Fact]
    public void Build_Returns42CellsStartingOnMonday()
    {
        IReadOnlyList<CalendarDay> cells = CalendarMonth.Build(2025, 1, new DateOnly(2025, 1, 15));

        Assert.Equal(42, cells.Count);
        Assert.Equal(DayOfWeek.Monday, cells[0].Date.DayOfWeek);
    }

    [Fact]
    public void Build_MarksTodayAndTaskDays()
    {
        DateOnly today = new(2025, 3, 12);
        IReadOnlyList<CalendarDay> cells = CalendarMonth.Build(
            2025, 3, today, new[] { today, today.AddDays(1) });

        Assert.True(cells.Single(c => c.Date == today).IsToday);
        Assert.True(cells.Single(c => c.Date == today).HasTasks);
        Assert.True(cells.Single(c => c.Date == today.AddDays(1)).HasTasks);
        Assert.False(cells.Single(c => c.Date == today.AddDays(2)).HasTasks);
    }

    [Fact]
    public void Build_FlagsCurrentMonthCorrectly()
    {
        IReadOnlyList<CalendarDay> cells = CalendarMonth.Build(2025, 2, new DateOnly(2025, 2, 10));

        Assert.All(cells.Where(c => c.Date.Month == 2 && c.Date.Year == 2025), c => Assert.True(c.IsCurrentMonth));
        Assert.All(cells.Where(c => c.Date.Month != 2), c => Assert.False(c.IsCurrentMonth));
    }

    [Fact]
    public void Build_RejectsInvalidMonth()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CalendarMonth.Build(2025, 13, new DateOnly(2025, 1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CalendarMonth.Build(2025, 0, new DateOnly(2025, 1, 1)));
    }

    [Theory]
    [InlineData(2025, 1, -1, 2024, 12)]
    [InlineData(2025, 12, 1, 2026, 1)]
    [InlineData(2025, 6, 12, 2026, 6)]
    [InlineData(2025, 6, -18, 2023, 12)]
    [InlineData(2026, 1, 0, 2026, 1)]
    public void Shift_NavigatesAcrossYearBoundaries(int year, int month, int delta, int expectedYear, int expectedMonth)
    {
        (int resultYear, int resultMonth) = CalendarMonth.Shift(year, month, delta);

        Assert.Equal(expectedYear, resultYear);
        Assert.Equal(expectedMonth, resultMonth);
    }

    [Fact]
    public void WeekdayHeaders_AreSevenAndStartWithMonday()
    {
        IReadOnlyList<string> headers = CalendarMonth.WeekdayHeaders();

        Assert.Equal(7, headers.Count);
        Assert.Equal("Mon", headers[0]);
    }

    [Fact]
    public void TaskFilter_PendingExcludesCompleted()
    {
        TaskItem[] tasks =
        [
            new() { Title = "A", IsCompleted = false },
            new() { Title = "B", IsCompleted = true },
        ];

        IReadOnlyList<TaskItem> pending = TaskService.ApplyFilter(tasks, TaskFilter.Pending);

        Assert.Single(pending);
        Assert.Equal("A", pending[0].Title);
    }

    [Fact]
    public void TaskFilter_SearchIsCaseInsensitive()
    {
        TaskItem[] tasks =
        [
            new() { Title = "Buy MILK", IsCompleted = false },
            new() { Title = "Water plants", IsCompleted = false },
        ];

        IReadOnlyList<TaskItem> matches = TaskService.ApplyFilter(tasks, TaskFilter.All, "milk");

        Assert.Single(matches);
    }

    [Fact]
    public void TaskFilter_OrdersByDueDateThenTitle()
    {
        TaskItem[] tasks =
        [
            new() { Title = "No date" },
            new() { Title = "Later", DueDate = DateTimeOffset.Now.AddDays(5) },
            new() { Title = "Sooner", DueDate = DateTimeOffset.Now.AddDays(1) },
        ];

        IReadOnlyList<TaskItem> ordered = TaskService.ApplyFilter(tasks, TaskFilter.All);

        Assert.Equal("Sooner", ordered[0].Title);
        Assert.Equal("Later", ordered[1].Title);
        Assert.Equal("No date", ordered[2].Title);
    }
}

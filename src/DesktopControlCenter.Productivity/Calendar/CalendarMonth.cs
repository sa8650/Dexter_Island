using System.Globalization;

namespace DesktopControlCenter.Productivity.Calendar;

/// <summary>A single cell in the month grid.</summary>
/// <param name="Date">Local date of the cell.</param>
/// <param name="IsCurrentMonth">False for the leading/trailing filler days.</param>
/// <param name="IsToday">True when the cell is today.</param>
/// <param name="HasTasks">True when at least one task is due on this day.</param>
public sealed record CalendarDay(DateOnly Date, bool IsCurrentMonth, bool IsToday, bool HasTasks)
{
    /// <summary>Day number shown in the cell.</summary>
    public int DayNumber => Date.Day;

    /// <summary>Accessible description used by screen readers and tooltips.</summary>
    public string Description =>
        Date.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture) +
        (HasTasks ? " — has tasks due" : string.Empty);
}

/// <summary>
/// Builds a calendar month grid and answers date questions for the calendar view.
/// </summary>
/// <remarks>
/// Pure functions only, so the grid can be verified without constructing any UI.
/// Weeks start on Monday, matching the Windows default for the supported locales.
/// </remarks>
public static class CalendarMonth
{
    /// <summary>Builds a six-week grid for a month.</summary>
    /// <param name="year">Calendar year.</param>
    /// <param name="month">Calendar month, 1..12.</param>
    /// <param name="today">Today's local date.</param>
    /// <param name="taskDates">Dates that have at least one task due.</param>
    /// <returns>42 cells, Monday first.</returns>
    public static IReadOnlyList<CalendarDay> Build(
        int year,
        int month,
        DateOnly today,
        IEnumerable<DateOnly>? taskDates = null)
    {
        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");
        }

        HashSet<DateOnly> datesWithTasks = taskDates is null ? [] : [.. taskDates];

        DateOnly firstOfMonth = new(year, month, 1);
        int offset = ((int)firstOfMonth.DayOfWeek + 6) % 7; // Monday = 0
        DateOnly gridStart = firstOfMonth.AddDays(-offset);

        List<CalendarDay> cells = new(42);
        for (int i = 0; i < 42; i++)
        {
            DateOnly date = gridStart.AddDays(i);
            cells.Add(new CalendarDay(
                date,
                date.Month == month && date.Year == year,
                date == today,
                datesWithTasks.Contains(date)));
        }

        return cells;
    }

    /// <summary>Advances or rewinds a year/month pair by a number of months.</summary>
    /// <param name="year">Starting year.</param>
    /// <param name="month">Starting month, 1..12.</param>
    /// <param name="months">Months to add; negative moves backwards.</param>
    public static (int Year, int Month) Shift(int year, int month, int months)
    {
        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");
        }

        int totalMonths = (year * 12) + (month - 1) + months;
        int newYear = Math.DivRem(totalMonths, 12, out int remainder);
        if (remainder < 0)
        {
            remainder += 12;
            newYear--;
        }

        return (newYear, remainder + 1);
    }

    /// <summary>Returns the localised month and year caption.</summary>
    /// <param name="year">Calendar year.</param>
    /// <param name="month">Calendar month.</param>
    public static string Caption(int year, int month) =>
        new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Unspecified)
            .ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>Returns the localised weekday headers, Monday first.</summary>
    public static IReadOnlyList<string> WeekdayHeaders()
    {
        DateTime reference = new(2024, 1, 1); // A Monday.
        List<string> headers = new(7);
        for (int i = 0; i < 7; i++)
        {
            headers.Add(reference.AddDays(i).ToString("ddd", CultureInfo.CurrentCulture));
        }

        return headers;
    }
}

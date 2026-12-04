using System.Globalization;

namespace LilCalendar.ViewModels;

/// <summary>One day in the week strip.</summary>
internal sealed class WeekDayViewModel(DateOnly date, DateOnly today)
{
    public DateOnly Date { get; } = date;

    public string DayName { get; } = CultureInfo.CurrentCulture.DateTimeFormat.GetShortestDayName(date.DayOfWeek);

    public string DayNumber { get; } = date.Day.ToString(CultureInfo.CurrentCulture);

    public bool IsToday { get; } = date == today;

    /// <summary>"Today" under today, the month under the first of a month, otherwise nothing.</summary>
    public string Caption { get; } = date == today
        ? "Today"
        : date.Day == 1 ? CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(date.Month) : string.Empty;

    public string AutomationName { get; } = date == today ? $"{DisplayFormat.LongDate(date)}, today" : DisplayFormat.LongDate(date);

    public static IReadOnlyList<WeekDayViewModel> WeekOf(DateOnly date, DateOnly today)
    {
        var first = StartOfWeek(date);
        return Enumerable.Range(0, 7).Select(i => new WeekDayViewModel(first.AddDays(i), today)).ToList();
    }

    public static DateOnly StartOfWeek(DateOnly date)
    {
        var firstDay = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        var offset = ((int)date.DayOfWeek - (int)firstDay + 7) % 7;
        return date.AddDays(-offset);
    }
}

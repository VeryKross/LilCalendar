using System.Globalization;

namespace LilCalendar.ViewModels;

/// <summary>Culture-aware date and time text, following the user's regional format settings.</summary>
internal static class DisplayFormat
{
    private static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static bool Uses12HourClock => Culture.DateTimeFormat.ShortTimePattern.Contains('t', StringComparison.Ordinal);

    /// <summary>"9:30 AM" or "09:30".</summary>
    public static string Time(DateTime value) => value.ToString("t", Culture);

    /// <summary>The timeline gutter label: "9 AM" or "09:00".</summary>
    public static string HourLabel(DateTime value) => value.ToString(Uses12HourClock ? "h tt" : "HH:mm", Culture).Trim();

    /// <summary>The current-time pill: "9:30" or "09:30".</summary>
    public static string Clock(DateTime value) => value.ToString(Uses12HourClock ? "h:mm" : "HH:mm", Culture);

    /// <summary>"May 12" or "12 May".</summary>
    public static string MonthDay(DateOnly value) => value.ToString("m", Culture);

    public static string MonthDay(DateTime value) => value.ToString("m", Culture);

    /// <summary>"Tuesday, May 12", with the year when it isn't the current year.</summary>
    public static string Heading(DateOnly date, DateOnly today)
    {
        var dayName = Culture.DateTimeFormat.GetDayName(date.DayOfWeek);
        var monthDay = MonthDay(date);
        return date.Year == today.Year ? $"{dayName}, {monthDay}" : $"{dayName}, {monthDay}, {date.Year}";
    }

    /// <summary>"Tuesday, May 12, 2026".</summary>
    public static string LongDate(DateOnly date) => $"{Culture.DateTimeFormat.GetDayName(date.DayOfWeek)}, {MonthDay(date)}, {date.Year}";

    public static string MonthYear(DateOnly date) => date.ToString("y", Culture);

    public static string Duration(TimeSpan span)
    {
        if (span.TotalDays >= 1 && span.TotalMinutes % 1440 == 0)
        {
            var days = (int)span.TotalDays;
            return days == 1 ? "1 day" : $"{days} days";
        }

        var hours = (int)span.TotalHours;
        var minutes = span.Minutes;
        return (hours, minutes) switch
        {
            (0, _) => $"{minutes} min",
            (_, 0) => hours == 1 ? "1 hr" : $"{hours} hr",
            _ => $"{hours} hr {minutes} min",
        };
    }
}

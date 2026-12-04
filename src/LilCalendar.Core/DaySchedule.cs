namespace LilCalendar.Core;

/// <summary>An hour gridline: minutes from the start of the day and the local wall-clock time it represents.</summary>
public readonly record struct HourMark(double Minute, DateTime WallClock);

/// <summary>A timed event placed on the day timeline, clipped to the day, with its overlap column.</summary>
public sealed record PositionedEvent(CalendarEvent Event, double StartMinute, double EndMinute, int Column, int ColumnCount);

/// <summary>Everything needed to draw one day: the all-day band, positioned timed events, and hour marks.</summary>
public sealed class DaySchedule
{
    /// <summary>Very short events are laid out as if they lasted this long so that they remain visible.</summary>
    public const double MinimumEventMinutes = 15;

    private DaySchedule(DayRange day, IReadOnlyList<CalendarEvent> allDay, IReadOnlyList<PositionedEvent> timed, IReadOnlyList<HourMark> hourMarks)
    {
        Day = day;
        AllDayEvents = allDay;
        TimedEvents = timed;
        HourMarks = hourMarks;
    }

    public DayRange Day { get; }

    /// <summary>All-day events and timed events lasting 24 hours or more.</summary>
    public IReadOnlyList<CalendarEvent> AllDayEvents { get; }

    public IReadOnlyList<PositionedEvent> TimedEvents { get; }

    public IReadOnlyList<HourMark> HourMarks { get; }

    public double TotalMinutes => Day.Length.TotalMinutes;

    public bool IsEmpty => AllDayEvents.Count == 0 && TimedEvents.Count == 0;

    public double? MinuteOf(DateTimeOffset instant) =>
        instant >= Day.Start && instant < Day.End ? (instant - Day.Start).TotalMinutes : null;

    public static bool OccursOn(CalendarEvent e, DayRange day)
    {
        if (e.IsAllDay)
        {
            return e.EndDate > e.StartDate
                ? day.Date >= e.StartDate && day.Date < e.EndDate
                : day.Date == e.StartDate;
        }

        return e.End > e.Start
            ? e.Start < day.End && e.End > day.Start
            : e.Start >= day.Start && e.Start < day.End;
    }

    public static DaySchedule Build(DateOnly date, TimeZoneInfo zone, IEnumerable<CalendarEvent> events)
    {
        var day = DayRange.For(date, zone);
        var occurring = events.Where(e => OccursOn(e, day)).ToList();

        var allDay = occurring
            .Where(IsAllDayBand)
            .OrderBy(e => e.IsAllDay ? e.StartDate.ToDateTime(TimeOnly.MinValue) : e.Start.UtcDateTime)
            .ThenBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var timed = LayOut(day, occurring.Where(e => !IsAllDayBand(e)));
        return new DaySchedule(day, allDay, timed, BuildHourMarks(day, zone));
    }

    private static bool IsAllDayBand(CalendarEvent e) => e.IsAllDay || e.End - e.Start >= TimeSpan.FromHours(24);

    private static List<HourMark> BuildHourMarks(DayRange day, TimeZoneInfo zone)
    {
        var marks = new List<HourMark>(25);
        for (var t = day.Start; t < day.End; t = t.AddHours(1))
        {
            marks.Add(new HourMark((t - day.Start).TotalMinutes, TimeZoneInfo.ConvertTime(t, zone).DateTime));
        }

        return marks;
    }

    private static List<PositionedEvent> LayOut(DayRange day, IEnumerable<CalendarEvent> timedEvents)
    {
        var items = timedEvents
            .Select(e =>
            {
                var start = e.Start < day.Start ? day.Start : e.Start;
                var end = e.End > day.End ? day.End : e.End;
                if (end < start)
                {
                    end = start;
                }

                var startMinute = (start - day.Start).TotalMinutes;
                var endMinute = (end - day.Start).TotalMinutes;
                return new Slot(e, startMinute, endMinute, Math.Max(endMinute, startMinute + MinimumEventMinutes));
            })
            .OrderBy(s => s.StartMinute)
            .ThenByDescending(s => s.EndMinute - s.StartMinute)
            .ThenBy(s => s.Event.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var result = new List<PositionedEvent>(items.Count);
        var cluster = new List<(Slot Slot, int Column)>();
        var columnEnds = new List<double>();
        var clusterEnd = double.MinValue;

        foreach (var slot in items)
        {
            if (cluster.Count > 0 && slot.StartMinute >= clusterEnd)
            {
                Flush();
            }

            var column = columnEnds.FindIndex(end => end <= slot.StartMinute);
            if (column < 0)
            {
                column = columnEnds.Count;
                columnEnds.Add(slot.VisualEnd);
            }
            else
            {
                columnEnds[column] = slot.VisualEnd;
            }

            cluster.Add((slot, column));
            clusterEnd = Math.Max(clusterEnd, slot.VisualEnd);
        }

        Flush();
        return result;

        void Flush()
        {
            foreach (var (slot, column) in cluster)
            {
                result.Add(new PositionedEvent(slot.Event, slot.StartMinute, slot.EndMinute, column, columnEnds.Count));
            }

            cluster.Clear();
            columnEnds.Clear();
            clusterEnd = double.MinValue;
        }
    }

    private sealed record Slot(CalendarEvent Event, double StartMinute, double EndMinute, double VisualEnd);
}

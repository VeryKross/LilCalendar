using LilCalendar.Core;

namespace LilCalendar.ViewModels;

/// <summary>One event as shown on the timeline, in the all-day band, and in the details panel.</summary>
internal sealed class EventItemViewModel : ObservableObject
{
    /// <summary>Cards shorter than this many minutes show the title and location on one line.</summary>
    private const double CompactMinutes = 40;

    /// <summary>Cards shorter than this many minutes use smaller text so that one line fits.</summary>
    private const double TinyMinutes = 25;

    private bool isPast;

    public EventItemViewModel(CalendarEvent e, DateOnly date, TimeZoneInfo zone, PositionedEvent? position = null)
    {
        Event = e;
        Title = string.IsNullOrWhiteSpace(e.Title) ? "(No title)" : e.Title.Trim();
        Location = e.Location?.Trim() ?? string.Empty;

        if (position is not null)
        {
            StartMinute = position.StartMinute;
            EndMinute = position.EndMinute;
            Column = position.Column;
            ColumnCount = position.ColumnCount;
        }

        if (e.IsAllDay)
        {
            var lastDay = e.EndDate > e.StartDate ? e.EndDate.AddDays(-1) : e.StartDate;
            var days = lastDay.DayNumber - e.StartDate.DayNumber + 1;
            TimeText = days <= 1 ? "All day" : $"All day · {DisplayFormat.MonthDay(e.StartDate)} – {DisplayFormat.MonthDay(lastDay)}";
            DetailsTimeText = days <= 1 ? "All day" : $"{TimeText} ({DisplayFormat.Duration(TimeSpan.FromDays(days))})";
        }
        else
        {
            var start = TimeZoneInfo.ConvertTime(e.Start, zone).DateTime;
            var end = TimeZoneInfo.ConvertTime(e.End, zone).DateTime;
            TimeText = $"{Part(start, date, isEnd: false)} – {Part(end, date, isEnd: true)}";
            var length = e.End - e.Start;
            DetailsTimeText = length > TimeSpan.Zero ? $"{TimeText} ({DisplayFormat.Duration(length)})" : TimeText;
        }

        IsCompact = position is not null && EndMinute - StartMinute < CompactMinutes;
        IsTiny = position is not null && EndMinute - StartMinute < TinyMinutes;
        StatusText = string.Join(" · ", new[]
        {
            ShowAsText(e.ShowAs),
            ResponseText(e.Response),
            e.IsRecurring ? "Recurring" : null,
            e.IsOnlineMeeting ? "Online meeting" : null,
            e.IsPrivate ? "Private" : null,
        }.Where(s => !string.IsNullOrEmpty(s)));

        AutomationName = string.Join(", ", new[] { Title, TimeText, Location, StatusText }.Where(s => !string.IsNullOrEmpty(s)));
    }

    public CalendarEvent Event { get; }

    public string Title { get; }

    public string Location { get; }

    public bool HasLocation => Location.Length > 0;

    public double StartMinute { get; }

    public double EndMinute { get; }

    public int Column { get; }

    public int ColumnCount { get; } = 1;

    /// <summary>The time range as shown on a card, with day names when the event crosses midnight.</summary>
    public string TimeText { get; }

    public string DetailsTimeText { get; }

    /// <summary>Show as, response, and flags, for example "Busy · Accepted · Recurring".</summary>
    public string StatusText { get; }

    public string AutomationName { get; }

    public bool IsCompact { get; }

    public bool IsTiny { get; }

    public bool IsTentative => Event.ShowAs == FreeBusyStatus.Tentative;

    public bool IsFree => Event.ShowAs == FreeBusyStatus.Free;

    public bool IsOutOfOffice => Event.ShowAs == FreeBusyStatus.OutOfOffice;

    public bool IsDeclined => Event.Response == ResponseStatus.Declined;

    public bool IsRecurring => Event.IsRecurring;

    public bool IsOnlineMeeting => Event.IsOnlineMeeting;

    public bool IsPrivate => Event.IsPrivate;

    public bool IsPast
    {
        get => isPast;
        set
        {
            if (SetProperty(ref isPast, value))
            {
                OnPropertyChanged(nameof(IsDimmed));
            }
        }
    }

    /// <summary>Declined and finished events are drawn faded.</summary>
    public bool IsDimmed => IsDeclined || IsPast;

    public void UpdatePast(DateTimeOffset now) =>
        IsPast = !Event.IsAllDay && (Event.End > Event.Start ? Event.End <= now : Event.Start <= now);

    private static string Part(DateTime value, DateOnly date, bool isEnd)
    {
        var valueDate = DateOnly.FromDateTime(value);
        if (valueDate == date || (isEnd && valueDate == date.AddDays(1) && value.TimeOfDay == TimeSpan.Zero))
        {
            return DisplayFormat.Time(value);
        }

        return $"{value:ddd} {DisplayFormat.Time(value)}";
    }

    private static string? ShowAsText(FreeBusyStatus status) => status switch
    {
        FreeBusyStatus.Free => "Free",
        FreeBusyStatus.Tentative => "Tentative",
        FreeBusyStatus.Busy => "Busy",
        FreeBusyStatus.OutOfOffice => "Out of office",
        FreeBusyStatus.WorkingElsewhere => "Working elsewhere",
        _ => null,
    };

    private static string? ResponseText(ResponseStatus response) => response switch
    {
        ResponseStatus.Organizer => "Organizer",
        ResponseStatus.Accepted => "Accepted",
        ResponseStatus.TentativelyAccepted => "Tentatively accepted",
        ResponseStatus.Declined => "Declined",
        ResponseStatus.NotResponded => "Not responded",
        _ => null,
    };
}

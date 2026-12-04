using System.Net;
using LilCalendar.Core.Ics;

namespace LilCalendar.Core.Tests;

public class IcsFeedTests
{
    private const string Header = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:Microsoft Exchange Server 2010
        BEGIN:VTIMEZONE
        TZID:Pacific Standard Time
        BEGIN:STANDARD
        DTSTART:16010101T020000
        TZOFFSETFROM:-0700
        TZOFFSETTO:-0800
        RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=1SU;BYMONTH=11
        END:STANDARD
        BEGIN:DAYLIGHT
        DTSTART:16010101T020000
        TZOFFSETFROM:-0800
        TZOFFSETTO:-0700
        RRULE:FREQ=YEARLY;INTERVAL=1;BYDAY=2SU;BYMONTH=3
        END:DAYLIGHT
        END:VTIMEZONE

        """;

    private static string Feed(params string[] events) =>
        (Header + string.Join("\n", events) + "\nEND:VCALENDAR\n").Replace("\r\n", "\n").Replace("\n", "\r\n");

    private static string Event(string uid, string body) => $"BEGIN:VEVENT\nUID:{uid}\n{body.Trim()}\nEND:VEVENT";

    private static IReadOnlyList<CalendarEvent> Day(string feed, int month, int day, int year = 2025)
    {
        var date = new DateOnly(year, month, day);
        var start = DayRange.StartOfDay(date, Zones.Pacific);
        var end = DayRange.StartOfDay(date.AddDays(1), Zones.Pacific);
        return IcsFeed.Expand(IcsFeed.Parse(feed), start, end, Zones.Pacific);
    }

    [Fact]
    public void ReadsTimedUtcAllDayAndFloatingEvents()
    {
        var feed = Feed(
            Event("tz", """
                SUMMARY:Standup
                DTSTART;TZID=Pacific Standard Time:20251204T090000
                DTEND;TZID=Pacific Standard Time:20251204T093000
                LOCATION:Room 1
                """),
            Event("utc", "SUMMARY:Review\nDTSTART:20251204T200000Z\nDTEND:20251204T210000Z"),
            Event("allday", "SUMMARY:Holiday\nDTSTART;VALUE=DATE:20251204\nDTEND;VALUE=DATE:20251205"),
            Event("floating", "SUMMARY:Lunch\nDTSTART:20251204T120000\nDTEND:20251204T130000"),
            Event("other", "SUMMARY:Tomorrow\nDTSTART:20251205T200000Z\nDTEND:20251205T210000Z"));

        var events = Day(feed, 12, 4).ToDictionary(e => e.Title);

        Assert.Equal(["Holiday", "Lunch", "Review", "Standup"], events.Keys.Order());
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 4, 9), events["Standup"].Start);
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 4, 9, 30), events["Standup"].End);
        Assert.Equal("Room 1", events["Standup"].Location);
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 4, 12), events["Review"].Start);
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 4, 12), events["Lunch"].Start);
        Assert.True(events["Holiday"].IsAllDay);
        Assert.Equal(new DateOnly(2025, 12, 4), events["Holiday"].StartDate);
        Assert.Equal(new DateOnly(2025, 12, 5), events["Holiday"].EndDate);
    }

    [Fact]
    public void ExpandsWeeklySeriesWithExceptionsAndMovedOccurrences()
    {
        var feed = Feed(
            Event("weekly", """
                SUMMARY:Sync
                DTSTART;TZID=Pacific Standard Time:20251103T100000
                DTEND;TZID=Pacific Standard Time:20251103T103000
                RRULE:FREQ=WEEKLY;BYDAY=MO,TH;UNTIL=20251231T235959Z
                EXDATE;TZID=Pacific Standard Time:20251204T100000
                """),
            Event("weekly", """
                RECURRENCE-ID;TZID=Pacific Standard Time:20251201T100000
                SUMMARY:Sync (moved)
                DTSTART;TZID=Pacific Standard Time:20251202T150000
                DTEND;TZID=Pacific Standard Time:20251202T153000
                """));

        Assert.Empty(Day(feed, 12, 1));
        Assert.Empty(Day(feed, 12, 4));

        var moved = Assert.Single(Day(feed, 12, 2));
        Assert.Equal("Sync (moved)", moved.Title);
        Assert.True(moved.IsRecurring);
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 2, 15), moved.Start);

        var regular = Assert.Single(Day(feed, 12, 8));
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 8, 10), regular.Start);
        Assert.True(regular.IsRecurring);
        Assert.Empty(Day(feed, 1, 1, 2026));
    }

    [Fact]
    public void ExpandsMonthlyOrdinalWeekdayWithCountAcrossDaylightSavingTime()
    {
        var feed = Feed(Event("monthly", """
            SUMMARY:Board
            DTSTART;TZID=Pacific Standard Time:20251014T090000
            DTEND;TZID=Pacific Standard Time:20251014T100000
            RRULE:FREQ=MONTHLY;BYDAY=2TU;COUNT=3
            """));

        Assert.Equal(Zones.At(Zones.Pacific, 2025, 11, 11, 9), Assert.Single(Day(feed, 11, 11)).Start);
        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 9, 9), Assert.Single(Day(feed, 12, 9)).Start);
        Assert.Empty(Day(feed, 1, 13, 2026));
    }

    [Fact]
    public void SkipsCanceledEventsAndCanceledOccurrences()
    {
        var feed = Feed(
            Event("gone", "SUMMARY:Gone\nSTATUS:CANCELLED\nDTSTART:20251204T170000Z\nDTEND:20251204T180000Z"),
            Event("daily", "SUMMARY:Daily\nDTSTART:20251201T170000Z\nDTEND:20251201T173000Z\nRRULE:FREQ=DAILY"),
            Event("daily", "RECURRENCE-ID:20251204T170000Z\nSTATUS:CANCELLED\nSUMMARY:Daily\nDTSTART:20251204T170000Z\nDTEND:20251204T173000Z"));

        Assert.Empty(Day(feed, 12, 4));
        Assert.Single(Day(feed, 12, 5));
    }

    [Fact]
    public void ReadsOutlookPropertiesFoldedLinesAndEscapes()
    {
        var feed = Feed(Event("details", """
            SUMMARY:Planning\, budget and
              roadmap
            DTSTART:20251204T170000Z
            DTEND:20251204T180000Z
            CLASS:PRIVATE
            X-MICROSOFT-CDO-BUSYSTATUS:OOF
            X-MICROSOFT-SKYPETEAMSMEETINGURL:https://teams.microsoft.com/l/meetup-join/abc
            """));

        var item = Assert.Single(Day(feed, 12, 4));
        Assert.Equal("Planning, budget and roadmap", item.Title);
        Assert.Equal(FreeBusyStatus.OutOfOffice, item.ShowAs);
        Assert.True(item.IsPrivate);
        Assert.True(item.IsOnlineMeeting);
        Assert.False(item.IsRecurring);
    }

    [Fact]
    public void TreatsUnknownTimeZonesAsTheUsersOwnZone()
    {
        var feed = Feed(Event("custom", """
            SUMMARY:Custom zone
            DTSTART;TZID=Customized Time Zone:20251204T080000
            DTEND;TZID=Customized Time Zone:20251204T090000
            """));

        Assert.Equal(Zones.At(Zones.Pacific, 2025, 12, 4, 8), Assert.Single(Day(feed, 12, 4)).Start);
    }

    [Fact]
    public void RejectsResponsesThatAreNotCalendars()
    {
        var ex = Assert.Throws<CalendarSourceException>(() => IcsFeed.Parse("<!DOCTYPE html><html>Sign in</html>"));
        Assert.Equal(CalendarErrorKind.ServiceError, ex.Kind);
    }

    [Theory]
    [InlineData("webcal://example.com/cal.ics", "https://example.com/cal.ics")]
    [InlineData("  https://outlook.office365.com/owa/calendar/a/b/calendar.ics ", "https://outlook.office365.com/owa/calendar/a/b/calendar.ics")]
    [InlineData("ftp://example.com/cal.ics", null)]
    [InlineData("not a link", null)]
    [InlineData("", null)]
    public void NormalizesFeedLinks(string input, string? expected)
    {
        Assert.Equal(expected is not null, IcsFeed.TryNormalizeUrl(input, out var url));
        Assert.Equal(expected, url?.AbsoluteUri);
    }
}

public class IcsCalendarSourceTests
{
    private static readonly DateTimeOffset Start = Zones.At(Zones.Pacific, 2025, 12, 4, 0);

    private const string Feed = "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nBEGIN:VEVENT\r\nUID:a\r\nSUMMARY:A\r\n" +
        "DTSTART:20251204T170000Z\r\nDTEND:20251204T180000Z\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static (IcsCalendarSource Source, FixedTimeProvider Time) Create(StubHandler handler)
    {
        var time = new FixedTimeProvider(Start, Zones.Pacific);
        return (new IcsCalendarSource(new HttpClient(handler), new Uri("https://example.com/calendar.ics"), time), time);
    }

    [Fact]
    public async Task ReusesARecentDownloadAndRevalidatesWithTheEntityTag()
    {
        var handler = new StubHandler(request =>
        {
            if (request.Headers.IfNoneMatch.Count > 0)
            {
                return new HttpResponseMessage(HttpStatusCode.NotModified);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Feed) };
            response.Headers.ETag = new("\"v1\"");
            return response;
        });
        var (source, time) = Create(handler);

        Assert.Single(await source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));
        Assert.Empty(await source.GetEventsAsync(Start.AddDays(1), Start.AddDays(2), CancellationToken.None));
        Assert.Single(handler.Requests);

        time.Now += TimeSpan.FromMinutes(2);
        Assert.Single(await source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("\"v1\"", handler.Requests[1].Headers.IfNoneMatch.Single().Tag);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, CalendarErrorKind.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, CalendarErrorKind.AccessDenied)]
    [InlineData(HttpStatusCode.TooManyRequests, CalendarErrorKind.Throttled)]
    [InlineData(HttpStatusCode.InternalServerError, CalendarErrorKind.ServiceError)]
    public async Task MapsHttpErrors(HttpStatusCode status, CalendarErrorKind expected)
    {
        var (source, _) = Create(new StubHandler(_ => new HttpResponseMessage(status)));

        var ex = await Assert.ThrowsAsync<CalendarSourceException>(() => source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));
        Assert.Equal(expected, ex.Kind);
    }

    [Fact]
    public async Task MapsNetworkFailuresToOffline()
    {
        var (source, _) = Create(new StubHandler(_ => throw new HttpRequestException("no network")));

        var ex = await Assert.ThrowsAsync<CalendarSourceException>(() => source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));
        Assert.Equal(CalendarErrorKind.Offline, ex.Kind);
    }
}

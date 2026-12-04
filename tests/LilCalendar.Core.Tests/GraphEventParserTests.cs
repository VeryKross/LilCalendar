using LilCalendar.Core;
using LilCalendar.Core.Graph;

namespace LilCalendar.Core.Tests;

public class GraphEventParserTests
{
    private const string Page = """
        {
          "@odata.nextLink": "https://graph.microsoft.com/v1.0/me/calendarView?$skip=2",
          "value": [
            {
              "id": "AAA",
              "subject": "Design review",
              "isAllDay": false,
              "isCancelled": false,
              "showAs": "tentative",
              "type": "occurrence",
              "isOnlineMeeting": true,
              "sensitivity": "private",
              "responseStatus": { "response": "tentativelyAccepted", "time": "0001-01-01T00:00:00Z" },
              "location": { "displayName": " Room 4 " },
              "start": { "dateTime": "2025-12-04T10:00:00.0000000", "timeZone": "Pacific Standard Time" },
              "end": { "dateTime": "2025-12-04T11:00:00.0000000", "timeZone": "Pacific Standard Time" }
            },
            {
              "id": "BBB",
              "subject": null,
              "isAllDay": false,
              "start": { "dateTime": "2025-12-04T18:00:00.0000000", "timeZone": "UTC" },
              "end": { "dateTime": "2025-12-04T18:30:00.0000000", "timeZone": "UTC" }
            },
            {
              "id": "CCC",
              "subject": "Holiday",
              "isAllDay": true,
              "showAs": "oof",
              "type": "singleInstance",
              "start": { "dateTime": "2025-12-04T00:00:00.0000000", "timeZone": "Pacific Standard Time" },
              "end": { "dateTime": "2025-12-06T00:00:00.0000000", "timeZone": "Pacific Standard Time" }
            },
            {
              "id": "DDD",
              "subject": "Canceled sync",
              "isCancelled": true,
              "start": { "dateTime": "2025-12-04T12:00:00.0000000", "timeZone": "UTC" },
              "end": { "dateTime": "2025-12-04T13:00:00.0000000", "timeZone": "UTC" }
            }
          ]
        }
        """;

    [Fact]
    public void ParsesEventsAndSkipsCanceledOnes()
    {
        var page = GraphEventParser.Parse(Page, Zones.Pacific);

        Assert.Equal("https://graph.microsoft.com/v1.0/me/calendarView?$skip=2", page.NextLink);
        Assert.Equal(["AAA", "BBB", "CCC"], page.Events.Select(e => e.Id));

        var review = page.Events[0];
        Assert.Equal(new DateTimeOffset(2025, 12, 4, 10, 0, 0, TimeSpan.FromHours(-8)), review.Start);
        Assert.Equal(TimeSpan.FromHours(1), review.End - review.Start);
        Assert.Equal("Room 4", review.Location);
        Assert.Equal(FreeBusyStatus.Tentative, review.ShowAs);
        Assert.Equal(ResponseStatus.TentativelyAccepted, review.Response);
        Assert.True(review.IsRecurring && review.IsOnlineMeeting && review.IsPrivate);
    }

    [Fact]
    public void UtcTimesAndMissingSubjectsAreHandled()
    {
        var untitled = GraphEventParser.Parse(Page, Zones.Pacific).Events[1];

        Assert.Equal("(No title)", untitled.Title);
        Assert.Equal(new DateTimeOffset(2025, 12, 4, 18, 0, 0, TimeSpan.Zero), untitled.Start);
    }

    [Fact]
    public void AllDayEventsKeepTheirDates()
    {
        var holiday = GraphEventParser.Parse(Page, Zones.Pacific).Events[2];

        Assert.True(holiday.IsAllDay);
        Assert.Equal(new DateOnly(2025, 12, 4), holiday.StartDate);
        Assert.Equal(new DateOnly(2025, 12, 6), holiday.EndDate);
        Assert.Equal(FreeBusyStatus.OutOfOffice, holiday.ShowAs);
        Assert.False(holiday.IsRecurring);
    }

    [Fact]
    public void ConvertedAllDayEventRecoversItsOriginalDate()
    {
        const string json = """
            { "value": [ {
              "id": "X", "subject": "Tokyo holiday", "isAllDay": true, "originalStartTimeZone": "Tokyo Standard Time",
              "start": { "dateTime": "2025-12-03T07:00:00.0000000", "timeZone": "Pacific Standard Time" },
              "end": { "dateTime": "2025-12-04T07:00:00.0000000", "timeZone": "Pacific Standard Time" }
            } ] }
            """;

        var holiday = GraphEventParser.Parse(json, Zones.Pacific).Events.Single();

        Assert.Equal(new DateOnly(2025, 12, 4), holiday.StartDate);
        Assert.Equal(new DateOnly(2025, 12, 5), holiday.EndDate);
    }
}

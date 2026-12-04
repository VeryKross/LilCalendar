using System.Net;
using LilCalendar.Core;
using LilCalendar.Core.Graph;

namespace LilCalendar.Core.Tests;

public class GraphCalendarSourceTests
{
    private static readonly DateTimeOffset Start = new(2025, 12, 4, 0, 0, 0, TimeSpan.FromHours(-8));

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static GraphCalendarSource CreateSource(StubHandler handler) =>
        new(new HttpClient(handler), _ => Task.FromResult("token"), new FixedTimeProvider(Start, Zones.Pacific));

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    private static string EventJson(string id) => $$"""
        { "id": "{{id}}", "subject": "{{id}}",
          "start": { "dateTime": "2025-12-04T09:00:00", "timeZone": "Pacific Standard Time" },
          "end": { "dateTime": "2025-12-04T10:00:00", "timeZone": "Pacific Standard Time" } }
        """;

    [Fact]
    public async Task FollowsNextLinksAndSendsRequiredHeaders()
    {
        const string next = "https://graph.microsoft.com/v1.0/me/calendarView?$skiptoken=abc";
        var handler = new StubHandler(request => request.RequestUri!.Query.Contains("skiptoken")
            ? Json($$"""{ "value": [ {{EventJson("B")}} ] }""")
            : Json($$"""{ "value": [ {{EventJson("A")}} ], "@odata.nextLink": "{{next}}" }"""));

        var events = await CreateSource(handler).GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None);

        Assert.Equal(["A", "B"], events.Select(e => e.Id));
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(next, handler.Requests[1].RequestUri!.AbsoluteUri);
        Assert.All(handler.Requests, request =>
        {
            Assert.Equal("Bearer token", request.Headers.Authorization!.ToString());
            Assert.Equal("outlook.timezone=\"Pacific Standard Time\"", Assert.Single(request.Headers.GetValues("Prefer")));
        });

        var first = handler.Requests[0].RequestUri!.OriginalString;
        Assert.Contains("startDateTime=2025-12-04T00%3A00%3A00-08%3A00", first);
        Assert.Contains("endDateTime=2025-12-05T00%3A00%3A00-08%3A00", first);
        Assert.DoesNotContain("body", first);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, CalendarErrorKind.SignInRequired)]
    [InlineData(HttpStatusCode.Forbidden, CalendarErrorKind.AccessDenied)]
    [InlineData(HttpStatusCode.TooManyRequests, CalendarErrorKind.Throttled)]
    [InlineData(HttpStatusCode.InternalServerError, CalendarErrorKind.ServiceError)]
    public async Task MapsHttpFailures(HttpStatusCode status, CalendarErrorKind expected)
    {
        var source = CreateSource(new StubHandler(_ => new HttpResponseMessage(status)));

        var error = await Assert.ThrowsAsync<CalendarSourceException>(() => source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));

        Assert.Equal(expected, error.Kind);
    }

    [Fact]
    public async Task NetworkFailureMeansOffline()
    {
        var source = CreateSource(new StubHandler(_ => throw new HttpRequestException("no network")));

        var error = await Assert.ThrowsAsync<CalendarSourceException>(() => source.GetEventsAsync(Start, Start.AddDays(1), CancellationToken.None));

        Assert.Equal(CalendarErrorKind.Offline, error.Kind);
    }
}

using System.Net;
using System.Net.Http.Headers;
using Ical.Net;

namespace LilCalendar.Core.Ics;

/// <summary>
/// Reads a published iCalendar feed. The whole feed is downloaded in one request and kept for a short
/// time, so loading today and then prefetching the surrounding days costs a single download.
/// </summary>
public sealed class IcsCalendarSource(HttpClient http, Uri feedUrl, TimeProvider timeProvider) : ICalendarSource
{
    /// <summary>How long a downloaded feed is reused before it is checked again.</summary>
    public static readonly TimeSpan ReuseFor = TimeSpan.FromSeconds(60);

    private readonly SemaphoreSlim gate = new(1, 1);
    private Calendar? calendar;
    private DateTimeOffset fetchedAt;
    private EntityTagHeaderValue? entityTag;
    private DateTimeOffset? lastModified;

    public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var feed = await GetCalendarAsync(cancellationToken).ConfigureAwait(false);
            var zone = timeProvider.LocalTimeZone;
            return await Task.Run(() => IcsFeed.Expand(feed, start, end, zone), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<Calendar> GetCalendarAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (calendar is not null && now - fetchedAt < ReuseFor)
        {
            return calendar;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, feedUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/calendar"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.5));
        if (calendar is not null)
        {
            if (entityTag is not null)
            {
                request.Headers.IfNoneMatch.Add(entityTag);
            }
            else if (lastModified is not null)
            {
                request.Headers.IfModifiedSince = lastModified;
            }
        }

        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotModified && calendar is not null)
            {
                fetchedAt = now;
                return calendar;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw MapStatus(response.StatusCode);
            }

            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var parsed = await Task.Run(() => IcsFeed.Parse(text), cancellationToken).ConfigureAwait(false);
            calendar = parsed;
            fetchedAt = now;
            entityTag = response.Headers.ETag;
            lastModified = response.Content.Headers.LastModified;
            return parsed;
        }
        catch (HttpRequestException ex)
        {
            throw new CalendarSourceException(CalendarErrorKind.Offline, "Couldn't reach your calendar.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CalendarSourceException(CalendarErrorKind.Offline, "Your calendar didn't respond in time.", ex);
        }
    }

    private static CalendarSourceException MapStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone =>
            new(CalendarErrorKind.AccessDenied, "The calendar link no longer works. It may have been unpublished or reset."),
        HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable =>
            new(CalendarErrorKind.Throttled, "The calendar server is busy. Try again shortly."),
        _ => new(CalendarErrorKind.ServiceError, $"The calendar server returned an error ({(int)status})."),
    };
}

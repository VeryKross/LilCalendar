using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace LilCalendar.Core.Graph;

/// <summary>
/// Reads the signed-in user's primary calendar through <c>GET /me/calendarView</c>. It needs only the
/// delegated <c>Calendars.ReadBasic</c> permission and never requests bodies or attachments.
/// </summary>
public sealed class GraphCalendarSource(
    HttpClient http,
    Func<CancellationToken, Task<string>> accessTokenProvider,
    TimeProvider timeProvider) : ICalendarSource
{
    public const string CalendarViewUrl = "https://graph.microsoft.com/v1.0/me/calendarView";

    public const string SelectFields =
        "subject,start,end,isAllDay,isCancelled,location,showAs,isOnlineMeeting,type,responseStatus,sensitivity,originalStartTimeZone";

    public const int MaxPages = 20;

    public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var zone = timeProvider.LocalTimeZone;
        var preferZone = ToWindowsZoneId(zone);
        var events = new List<CalendarEvent>();
        var url = BuildUrl(start, end);

        for (var page = 0; url is not null; page++)
        {
            if (page >= MaxPages)
            {
                throw new CalendarSourceException(CalendarErrorKind.ServiceError, "The calendar returned more pages than expected.");
            }

            var token = await accessTokenProvider(cancellationToken).ConfigureAwait(false);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.TryAddWithoutValidation("Prefer", $"outlook.timezone=\"{preferZone}\"");

            GraphEventPage result;
            try
            {
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw MapStatus(response.StatusCode);
                }

                await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                result = await GraphEventParser.ParseAsync(body, zone, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new CalendarSourceException(CalendarErrorKind.Offline, "Couldn't reach Microsoft 365.", ex);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new CalendarSourceException(CalendarErrorKind.Offline, "Microsoft 365 didn't respond in time.", ex);
            }
            catch (JsonException ex)
            {
                throw new CalendarSourceException(CalendarErrorKind.ServiceError, "The calendar response couldn't be read.", ex);
            }

            events.AddRange(result.Events);
            url = result.NextLink;
        }

        return events;
    }

    public static string BuildUrl(DateTimeOffset start, DateTimeOffset end) =>
        $"{CalendarViewUrl}?startDateTime={FormatBoundary(start)}&endDateTime={FormatBoundary(end)}" +
        $"&$select={SelectFields}&$orderby=start/dateTime&$top=100";

    /// <summary>The <c>Prefer: outlook.timezone</c> header expects a Windows time zone name.</summary>
    public static string ToWindowsZoneId(TimeZoneInfo zone)
    {
        if (zone.Id.Equals("UTC", StringComparison.OrdinalIgnoreCase) || zone.Id.Equals("Etc/UTC", StringComparison.OrdinalIgnoreCase))
        {
            return "UTC";
        }

        return zone.HasIanaId && TimeZoneInfo.TryConvertIanaIdToWindowsId(zone.Id, out var windowsId) ? windowsId : zone.Id;
    }

    private static string FormatBoundary(DateTimeOffset value) =>
        Uri.EscapeDataString(value.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));

    private static CalendarSourceException MapStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => new(CalendarErrorKind.SignInRequired, "Sign-in is required."),
        HttpStatusCode.Forbidden => new(CalendarErrorKind.AccessDenied, "Access to the calendar was denied."),
        HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable =>
            new(CalendarErrorKind.Throttled, "Microsoft 365 is busy. Try again shortly."),
        _ => new(CalendarErrorKind.ServiceError, $"Microsoft 365 returned an error ({(int)status})."),
    };
}

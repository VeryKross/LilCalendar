using System.Net;
using System.Net.Http;
using LilCalendar.Core;
using LilCalendar.Core.Caching;
using LilCalendar.Core.Ics;
using LilCalendar.Infrastructure;

namespace LilCalendar.Services;

internal enum ConnectionKind
{
    NotConfigured,
    Sample,
    PublishedCalendar,
}

/// <summary>A calendar the app can show: a published calendar link, built-in sample data, or nothing yet.</summary>
internal interface ICalendarConnection
{
    ConnectionKind Kind { get; }

    /// <summary>Null until a calendar has been connected.</summary>
    CalendarRepository? Repository { get; }
}

/// <summary>Made-up events for trying the app without connecting a calendar.</summary>
internal sealed class SampleConnection(SnapshotStore store, TimeProvider timeProvider, CalendarErrorKind? failWith) : ICalendarConnection
{
    public ConnectionKind Kind => ConnectionKind.Sample;

    public CalendarRepository? Repository { get; } = new(
        new SampleCalendarSource(timeProvider, TimeSpan.FromMilliseconds(600), failWith), store, "sample", timeProvider);
}

/// <summary>No calendar link has been saved yet.</summary>
internal sealed class NotConfiguredConnection : ICalendarConnection
{
    public ConnectionKind Kind => ConnectionKind.NotConfigured;

    public CalendarRepository? Repository => null;
}

/// <summary>A calendar published as an iCalendar (ICS) link, such as one published from Outlook.</summary>
internal sealed class PublishedCalendarConnection(Uri url, SnapshotStore store, TimeProvider timeProvider) : ICalendarConnection
{
    private static readonly HttpClient Http = CreateClient();

    public ConnectionKind Kind => ConnectionKind.PublishedCalendar;

    public CalendarRepository? Repository { get; } =
        new(new IcsCalendarSource(Http, url, timeProvider), store, CacheKeyFor(url), timeProvider);

    /// <summary>Cached days are keyed by the link, so a different link never shows another calendar's days.</summary>
    public static string CacheKeyFor(Uri url) => SnapshotStore.CalendarKeyFor("ics:" + url.AbsoluteUri);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"LilCalendar/{typeof(PublishedCalendarConnection).Assembly.GetName().Version}");
        return client;
    }
}

internal sealed class ConnectionFactory(AppSettings settings, SnapshotStore store, TimeProvider timeProvider, CalendarErrorKind? sampleFailure)
{
    public AppSettings Settings => settings;

    public SnapshotStore Store => store;

    public ICalendarConnection Create(bool sample)
    {
        if (sample)
        {
            return new SampleConnection(store, timeProvider, sampleFailure);
        }

        return settings.GetCalendarUrl() is { } url
            ? new PublishedCalendarConnection(url, store, timeProvider)
            : new NotConfiguredConnection();
    }
}

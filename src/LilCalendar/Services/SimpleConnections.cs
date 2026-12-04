using LilCalendar.Core;
using LilCalendar.Core.Caching;
using LilCalendar.Infrastructure;

namespace LilCalendar.Services;

/// <summary>Made-up events for trying the app without a Microsoft 365 connection.</summary>
internal sealed class SampleConnection(SnapshotStore store, TimeProvider timeProvider, CalendarErrorKind? failWith) : ICalendarConnection
{
    public ConnectionKind Kind => ConnectionKind.Sample;

    public CalendarRepository? Repository { get; } = new(
        new SampleCalendarSource(timeProvider, TimeSpan.FromMilliseconds(600), failWith), store, "sample", timeProvider);

    public string? AccountName => "Sample data";

    public Task<ConnectResult> EnsureConnectedAsync(CancellationToken cancellationToken) => Task.FromResult(ConnectResult.Ready);

    public Task<ConnectResult> SignInInteractiveAsync(CancellationToken cancellationToken) => Task.FromResult(ConnectResult.Ready);

    public Task SignOutAsync() => Task.CompletedTask;
}

/// <summary>No client ID has been configured yet.</summary>
internal sealed class NotConfiguredConnection : ICalendarConnection
{
    public ConnectionKind Kind => ConnectionKind.NotConfigured;

    public CalendarRepository? Repository => null;

    public string? AccountName => null;

    public Task<ConnectResult> EnsureConnectedAsync(CancellationToken cancellationToken) => Task.FromResult(new ConnectResult(ConnectStatus.NotConfigured));

    public Task<ConnectResult> SignInInteractiveAsync(CancellationToken cancellationToken) => Task.FromResult(new ConnectResult(ConnectStatus.NotConfigured));

    public Task SignOutAsync() => Task.CompletedTask;
}

internal sealed class ConnectionFactory(
    AppSettings settings, SnapshotStore store, Func<IntPtr> parentWindow, TimeProvider timeProvider, CalendarErrorKind? sampleFailure)
{
    public AppSettings Settings => settings;

    public ICalendarConnection Create(bool sample)
    {
        if (sample)
        {
            return new SampleConnection(store, timeProvider, sampleFailure);
        }

        return settings.IsConfigured
            ? new GraphConnection(settings, store, parentWindow, timeProvider)
            : new NotConfiguredConnection();
    }
}

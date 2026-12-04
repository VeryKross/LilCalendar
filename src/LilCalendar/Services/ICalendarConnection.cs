using LilCalendar.Core;

namespace LilCalendar.Services;

internal enum ConnectionKind
{
    NotConfigured,
    Sample,
    Microsoft365,
}

internal enum ConnectStatus
{
    Ready,
    SignInRequired,
    NotConfigured,
    Canceled,
    Failed,
}

internal sealed record ConnectResult(ConnectStatus Status, CalendarSourceException? Error = null)
{
    public static ConnectResult Ready { get; } = new(ConnectStatus.Ready);
}

/// <summary>A calendar account the app can show: Microsoft 365 through Graph, built-in sample data, or nothing yet.</summary>
internal interface ICalendarConnection
{
    ConnectionKind Kind { get; }

    /// <summary>The repository for the bound account, or null until an account is connected.</summary>
    CalendarRepository? Repository { get; }

    /// <summary>The signed-in user name, once known.</summary>
    string? AccountName { get; }

    /// <summary>Connects without showing any UI, for example with the account used last time.</summary>
    Task<ConnectResult> EnsureConnectedAsync(CancellationToken cancellationToken);

    Task<ConnectResult> SignInInteractiveAsync(CancellationToken cancellationToken);

    Task SignOutAsync();
}

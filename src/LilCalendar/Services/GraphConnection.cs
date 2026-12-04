using System.Net.Http;
using LilCalendar.Auth;
using LilCalendar.Core;
using LilCalendar.Core.Caching;
using LilCalendar.Core.Graph;
using LilCalendar.Infrastructure;

namespace LilCalendar.Services;

/// <summary>
/// The user's Microsoft 365 calendar. When an account was connected before, its repository exists immediately so
/// that the cached day can be shown before the broker is even loaded.
/// </summary>
internal sealed class GraphConnection : ICalendarConnection
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly AppSettings settings;
    private readonly SnapshotStore store;
    private readonly Func<IntPtr> parentWindow;
    private readonly TimeProvider timeProvider;
    private GraphAuthenticator? authenticator;

    public GraphConnection(AppSettings settings, SnapshotStore store, Func<IntPtr> parentWindow, TimeProvider timeProvider)
    {
        this.settings = settings;
        this.store = store;
        this.parentWindow = parentWindow;
        this.timeProvider = timeProvider;

        if (settings.HomeAccountId is { Length: > 0 } accountId)
        {
            Repository = CreateRepository(accountId);
        }
    }

    public ConnectionKind Kind => ConnectionKind.Microsoft365;

    public CalendarRepository? Repository { get; private set; }

    public string? AccountName => authenticator?.Account?.Username;

    public async Task<ConnectResult> EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (settings.HomeAccountId is null && settings.SignedOut)
        {
            return new ConnectResult(ConnectStatus.SignInRequired);
        }

        try
        {
            var account = await GetAuthenticator().BindSilentlyAsync(cancellationToken);
            Adopt(account.HomeAccountId.Identifier);
            return ConnectResult.Ready;
        }
        catch (CalendarSourceException ex) when (ex.Kind == CalendarErrorKind.SignInRequired)
        {
            return new ConnectResult(ConnectStatus.SignInRequired, ex);
        }
        catch (CalendarSourceException ex)
        {
            return new ConnectResult(ConnectStatus.Failed, ex);
        }
    }

    public async Task<ConnectResult> SignInInteractiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            var account = await GetAuthenticator().SignInInteractiveAsync(cancellationToken);
            if (account is null)
            {
                return new ConnectResult(ConnectStatus.Canceled);
            }

            Adopt(account.HomeAccountId.Identifier);
            return ConnectResult.Ready;
        }
        catch (CalendarSourceException ex)
        {
            return new ConnectResult(ConnectStatus.Failed, ex);
        }
    }

    public async Task SignOutAsync()
    {
        if (authenticator is not null)
        {
            await authenticator.SignOutAsync();
        }

        authenticator = null;
        if (Repository is not null)
        {
            store.Clear(Repository.AccountKey);
        }

        Repository = null;
        settings.HomeAccountId = null;
        settings.SignedOut = true;
        settings.Save();
        Log.Info("Signed out; cached days for the account were removed.");
    }

    private void Adopt(string homeAccountId)
    {
        if (settings.HomeAccountId == homeAccountId && Repository is not null)
        {
            return;
        }

        if (settings.HomeAccountId is { Length: > 0 } previous && previous != homeAccountId)
        {
            store.Clear(SnapshotStore.AccountKeyFor(previous));
            Log.Info("Connected a different account; cached days for the previous account were removed.");
        }

        settings.HomeAccountId = homeAccountId;
        settings.SignedOut = false;
        settings.Save();
        Repository = CreateRepository(homeAccountId);
    }

    private CalendarRepository CreateRepository(string homeAccountId)
    {
        var source = new GraphCalendarSource(Http, ct => GetAuthenticator().GetAccessTokenAsync(ct), timeProvider);
        return new CalendarRepository(source, store, SnapshotStore.AccountKeyFor(homeAccountId), timeProvider);
    }

    /// <summary>Created on first use so that MSAL and the broker load after the first paint.</summary>
    private GraphAuthenticator GetAuthenticator() =>
        authenticator ??= new GraphAuthenticator(settings.ClientId!, settings.EffectiveTenant, parentWindow, settings.HomeAccountId);
}

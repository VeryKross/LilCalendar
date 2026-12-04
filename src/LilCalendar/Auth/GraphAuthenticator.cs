using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using LilCalendar.Core;
using LilCalendar.Infrastructure;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;

namespace LilCalendar.Auth;

/// <summary>
/// Gets delegated Microsoft Graph tokens through the Windows account broker (WAM), so that sign-in uses the
/// accounts already on the PC. Tokens are only ever requested for one bound account; the bound account
/// never changes without an explicit interactive sign-in.
/// </summary>
internal sealed partial class GraphAuthenticator
{
    public static readonly string[] Scopes = ["https://graph.microsoft.com/Calendars.ReadBasic"];

    private static readonly TimeSpan TokenReuseMargin = TimeSpan.FromMinutes(5);

    private readonly IPublicClientApplication app;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly string? expectedHomeAccountId;
    private IAccount? account;
    private AuthenticationResult? lastResult;

    public GraphAuthenticator(string clientId, string tenant, Func<IntPtr> parentWindow, string? expectedHomeAccountId)
    {
        this.expectedHomeAccountId = expectedHomeAccountId;
        app = PublicClientApplicationBuilder
            .Create(clientId)
            .WithAuthority(AzureCloudInstance.AzurePublic, tenant)
            .WithDefaultRedirectUri()
            .WithParentActivityOrWindow(parentWindow)
            .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows) { Title = "LilCalendar" })
            .Build();
    }

    public IAccount? Account => account;

    /// <summary>
    /// Binds to the expected account without showing UI. With no expected account, the Windows sign-in account
    /// is used when it can get a token silently. Throws <see cref="CalendarSourceException"/> on failure.
    /// </summary>
    public async Task<IAccount> BindSilentlyAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await BindCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var bound = account ?? await BindCoreAsync(cancellationToken).ConfigureAwait(false);
            if (lastResult is { } cached && cached.ExpiresOn - DateTimeOffset.UtcNow > TokenReuseMargin)
            {
                return cached.AccessToken;
            }

            var result = await Run(() => app.AcquireTokenSilent(Scopes, bound).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
            lastResult = result;
            return result.AccessToken;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Shows the Windows account picker. Returns null when the user cancels.</summary>
    public async Task<IAccount?> SignInInteractiveAsync(CancellationToken cancellationToken)
    {
        // Stay on the calling (UI) thread: the broker parents its dialog to the app window.
        await gate.WaitAsync(cancellationToken);
        try
        {
            var result = await Run(() => app.AcquireTokenInteractive(Scopes).WithPrompt(Prompt.SelectAccount).ExecuteAsync(cancellationToken));
            account = result.Account;
            lastResult = result;
            return result.Account;
        }
        catch (MsalClientException ex) when (ex.ErrorCode == MsalError.AuthenticationCanceledError)
        {
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SignOutAsync()
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var target = account;
            account = null;
            lastResult = null;
            if (target is not null)
            {
                try
                {
                    await app.RemoveAsync(target).ConfigureAwait(false);
                }
                catch (MsalException ex)
                {
                    Log.Warn($"Sign-out couldn't remove the account from the broker ({ex.ErrorCode}).");
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IAccount> BindCoreAsync(CancellationToken cancellationToken)
    {
        if (account is not null)
        {
            return account;
        }

        if (expectedHomeAccountId is not null)
        {
            var known = await Run(() => app.GetAccountsAsync()).ConfigureAwait(false);
            var match = known.FirstOrDefault(a => a.HomeAccountId?.Identifier == expectedHomeAccountId);
            if (match is not null)
            {
                lastResult = await Run(() => app.AcquireTokenSilent(Scopes, match).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
                account = lastResult.Account ?? match;
                return account;
            }
        }

        AuthenticationResult result;
        try
        {
            result = await Run(() => app.AcquireTokenSilent(Scopes, PublicClientApplication.OperatingSystemAccount).ExecuteAsync(cancellationToken))
                .ConfigureAwait(false);
        }
        catch (CalendarSourceException ex) when (ex.Kind is CalendarErrorKind.AccessDenied or CalendarErrorKind.ServiceError)
        {
            // The Windows account may simply not belong to this tenant; ask for an explicit sign-in instead.
            throw new CalendarSourceException(CalendarErrorKind.SignInRequired, "Sign in to connect your calendar.", ex);
        }

        if (expectedHomeAccountId is not null && result.Account?.HomeAccountId?.Identifier != expectedHomeAccountId)
        {
            throw new CalendarSourceException(CalendarErrorKind.SignInRequired, "Sign in again to keep using the same account.");
        }

        lastResult = result;
        account = result.Account ?? throw new CalendarSourceException(CalendarErrorKind.SignInRequired, "Sign in to connect your calendar.");
        return account;
    }

    private static async Task<T> Run<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (MsalException ex) when (ex is not MsalClientException { ErrorCode: MsalError.AuthenticationCanceledError })
        {
            throw Map(ex);
        }
        catch (HttpRequestException ex)
        {
            throw new CalendarSourceException(CalendarErrorKind.Offline, "You're offline.", ex);
        }
    }

    internal static CalendarSourceException Map(MsalException ex)
    {
        var code = AadstsCode().Match(ex.Message) is { Success: true } m ? m.Value : null;
        Log.Warn($"Authentication failed: {ex.GetType().Name} {ex.ErrorCode}{(code is null ? string.Empty : " " + code)}");

        switch (code)
        {
            case "AADSTS65001" or "AADSTS90094" or "AADSTS90008":
                return new CalendarSourceException(
                    CalendarErrorKind.AccessDenied,
                    "Your organization needs to approve LilCalendar's access to your calendar. Ask an administrator to grant consent for the app registration.",
                    ex);
            case "AADSTS53003" or "AADSTS53000" or "AADSTS50105":
                return new CalendarSourceException(CalendarErrorKind.AccessDenied, $"Your organization's sign-in policy blocked access ({code}).", ex);
            case "AADSTS50194":
                return new CalendarSourceException(
                    CalendarErrorKind.ServiceError, "The app registration is single-tenant. Enter your tenant ID in Connection settings (AADSTS50194).", ex);
            case "AADSTS700016" or "AADSTS90002":
                return new CalendarSourceException(
                    CalendarErrorKind.ServiceError, $"The client ID or tenant wasn't found. Check Connection settings ({code}).", ex);
            case "AADSTS50011" or "AADSTS500113":
                return new CalendarSourceException(
                    CalendarErrorKind.ServiceError, $"The app registration is missing the broker redirect URI. See the README ({code}).", ex);
            case "AADSTS7000218":
                return new CalendarSourceException(
                    CalendarErrorKind.ServiceError, "Turn on \"Allow public client flows\" in the app registration (AADSTS7000218).", ex);
        }

        if (ex is MsalUiRequiredException)
        {
            return new CalendarSourceException(CalendarErrorKind.SignInRequired, "Sign in again to see your calendar.", ex);
        }

        if (!NetworkInterface.GetIsNetworkAvailable() || ex.ErrorCode == MsalError.RequestTimeout || ex.InnerException is HttpRequestException)
        {
            return new CalendarSourceException(CalendarErrorKind.Offline, "You're offline.", ex);
        }

        if (ex is MsalServiceException { StatusCode: 429 or >= 500 })
        {
            return new CalendarSourceException(CalendarErrorKind.Throttled, "Microsoft 365 is busy. Try again in a minute.", ex);
        }

        var suffix = code ?? ex.ErrorCode;
        return new CalendarSourceException(CalendarErrorKind.ServiceError, $"Sign-in didn't work ({suffix}).", ex);
    }

    [GeneratedRegex(@"AADSTS\d+")]
    private static partial Regex AadstsCode();
}

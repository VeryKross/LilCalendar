# LilCalendar

A small Windows app that shows your Microsoft 365 calendar for today, right away. Pin it to the
taskbar, click it, and your day is there. It replaces the day-at-a-glance view of the Windows
"Calendar" app, which is being discontinued.

![LilCalendar showing a day of sample events](docs/screenshot.png)

## Features

- Opens straight to today: a header with the date, a week strip, all-day events, and a timeline
  that scrolls to the current time with a "now" line.
- Shows the last copy of the day instantly, then refreshes from Microsoft 365 in the background.
- Go to any day with the previous and next buttons, the week strip, or the month picker (click the date).
- Click an event to see its full title, time and length, location, free/busy status, and your response,
  and whether it's recurring, online, or private.
- Read-only. LilCalendar can't create, change, or delete events.
- Follows Windows dark, light, and high-contrast themes, text scaling, and keyboard navigation.
- One copy at a time: clicking the taskbar icon again brings the open window forward.

## Requirements

- Windows 10 or Windows 11, x64 or Arm64.
- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build it.
- A Microsoft 365 work or school account, and an app registration in your organization
  (see [Connect to Microsoft 365](#connect-to-microsoft-365)). Personal Outlook.com accounts aren't
  supported yet.

## Install

From a PowerShell prompt in the repository folder:

```powershell
.\scripts\Install.ps1 -Launch
```

The script builds LilCalendar, copies it to `%LOCALAPPDATA%\Programs\LilCalendar`, adds a
**LilCalendar** entry to the Start menu, and starts it. It doesn't need administrator rights. Run it
again to update.

If the .NET 10 Desktop Runtime is installed, the app uses it and is about 5 MB. Otherwise the script
bundles the runtime (about 150 MB). Use `-SelfContained` or `-FrameworkDependent` to choose.

To pin LilCalendar to the taskbar, open Start, find **LilCalendar**, right-click it, and choose
**Pin to taskbar**. Windows doesn't let apps pin themselves.

To uninstall:

```powershell
.\scripts\Install.ps1 -Uninstall              # Keeps your settings and cached days
.\scripts\Install.ps1 -Uninstall -RemoveData  # Removes everything
```

If PowerShell won't run the scripts, run
`Set-ExecutionPolicy -Scope CurrentUser RemoteSigned` first, or start them with
`powershell -ExecutionPolicy Bypass -File .\scripts\Install.ps1`.

## Connect to Microsoft 365

LilCalendar reads your calendar through Microsoft Graph. Microsoft requires every app that does this to
have an *app registration* in your organization's Microsoft Entra ID tenant, which gives it a client ID.
LilCalendar doesn't ship with one, so you create your own. It's free, and it needs only one
permission: **Calendars.ReadBasic**, which reads event times, titles, and locations but not event
bodies or attachments.

Many organizations limit who can register apps or approve permissions. If you get stuck, send this
section to your IT administrator.

### Option 1: Use the script

The script uses the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli-windows)
(`winget install Microsoft.AzureCLI`). You don't need an Azure subscription.

```powershell
.\scripts\Register-App.ps1
```

It signs you in, creates a registration named **LilCalendar** (or reuses yours), configures it, and saves
the client ID and tenant to LilCalendar's settings. Add `-GrantAdminConsent` if you're an administrator
and want to approve the permission for everyone, or `-TenantId <tenant>` to choose a tenant.

If someone else created the registration, connect to it with:

```powershell
.\scripts\Register-App.ps1 -ClientId <client-id> -TenantId <tenant-id-or-domain>
```

### Option 2: Use the Microsoft Entra admin center

1. Go to the [Microsoft Entra admin center](https://entra.microsoft.com), then **Identity** >
   **Applications** > **App registrations** > **New registration**.
2. Name it **LilCalendar**, choose **Accounts in this organizational directory only**, and leave
   **Redirect URI** empty. Select **Register**.
3. On the **Overview** page, copy the **Application (client) ID** and **Directory (tenant) ID**.
4. Open **Authentication** > **Add a platform** > **Mobile and desktop applications**. Add these
   redirect URIs, replacing `<client-id>` with your client ID:
   - `ms-appx-web://microsoft.aad.brokerplugin/<client-id>`
   - `http://localhost`
5. Still on **Authentication**, set **Allow public client flows** to **Yes**, and select **Save**.
6. Open **API permissions** > **Add a permission** > **Microsoft Graph** > **Delegated permissions**,
   select **Calendars.ReadBasic**, and select **Add permissions**. If your organization requires it,
   an administrator selects **Grant admin consent**. You can remove the default **User.Read**
   permission; LilCalendar doesn't use it.
7. In LilCalendar, open the **⋯** menu > **Connection settings…**, paste the client ID and tenant ID,
   and select **Save**.

### Signing in

LilCalendar signs in through Windows, so it usually picks up the account you use for Windows without
asking. If it can't, select **Sign in** and choose your account. The first time, you may be asked to
approve LilCalendar reading your calendar. To switch accounts, use **⋯** > **Sign out**, then
**Sign in**.

## Using LilCalendar

| Key | Action |
|---|---|
| Ctrl+Left / Ctrl+Right | Previous or next day |
| Ctrl+Shift+Left / Ctrl+Shift+Right | Previous or next week |
| Alt+T | Today |
| Ctrl+G | Open the month picker |
| Arrow keys (in the picker) | Move by day or week |
| Page Up / Page Down (in the picker) | Previous or next month |
| Enter or Space (in the picker) | Go to the selected day |
| F5 | Refresh |
| Esc | Close event details, then the picker, then the window |

The timeline refreshes every few minutes while LilCalendar is open, and when you switch back to it
after a minute or more.
The status bar shows when it was last updated, or what went wrong and how to fix it.

### Sample data

To try LilCalendar without connecting, choose **⋯** > **Show sample data**, or start it with
`LilCalendar.exe --sample`. Sample data never touches your account or cached calendar.

To see how errors look, use `--sample-fail=offline`, `auth`, `busy`, `denied`, or `error`.

## Privacy

- LilCalendar talks only to Microsoft Graph (`graph.microsoft.com`) and Microsoft sign-in. There's no
  telemetry.
- It keeps a copy of nearby days (about a week back and two weeks ahead) so it can open instantly and
  work offline. The copy is in `%LOCALAPPDATA%\LilCalendar\cache`, encrypted with Windows Data
  Protection so that only your Windows account can read it.
- Sign-in tokens are held by Windows, not by LilCalendar.
- Settings are in `%LOCALAPPDATA%\LilCalendar\settings.json`. A diagnostic log,
  `lilcalendar.log`, records what happened (for example, "refresh failed: offline") but never event
  details.
- Signing out deletes the cached calendar.

Set the `LILCALENDAR_HOME` environment variable to keep settings, cache, and log somewhere else.

## Troubleshooting

| Message or code | What to do |
|---|---|
| AADSTS50194 | The registration is single-tenant. Enter the tenant ID in **Connection settings**. |
| AADSTS65001, or "Need admin approval" | Your organization requires an administrator to approve Calendars.ReadBasic. Ask them to select **Grant admin consent** on the registration's **API permissions** page. |
| AADSTS7000218 | Set **Allow public client flows** to **Yes** on the registration's **Authentication** page. |
| AADSTS50011 | A redirect URI is missing. Add both URIs from step 4 of [Option 2](#option-2-use-the-microsoft-entra-admin-center). |
| AADSTS700016 | The client ID is wrong, or the registration is in a different tenant. |
| AADSTS53003 or AADSTS530033 | A Conditional Access policy blocked sign-in, for example because the device isn't managed. Contact your IT administrator. |
| "You're offline" | LilCalendar shows the cached copy when it has one. Days you haven't viewed recently need a connection. |

For more detail, look in `%LOCALAPPDATA%\LilCalendar\lilcalendar.log`.

## Building and testing

```powershell
dotnet build LilCalendar.slnx
dotnet test tests\LilCalendar.Core.Tests
dotnet run --project src\LilCalendar -- --sample
```

The solution has three projects:

- `src\LilCalendar.Core`: calendar model, day layout, caching, and the Microsoft Graph client.
- `src\LilCalendar`: the WPF app, sign-in (MSAL with the Windows account broker), and settings.
- `tests\LilCalendar.Core.Tests`: unit tests.

## License

[MIT](LICENSE)

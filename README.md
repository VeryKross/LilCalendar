# LilCalendar

A small Windows app that shows your Outlook calendar for today, right away. Pin it to the
taskbar, click it, and your day is there. It replaces the day-at-a-glance view of the Windows
"Calendar" app, which is being discontinued.

![LilCalendar showing a day of sample events](docs/screenshot.png)

## Features

- Opens straight to today: a header with the date, a week strip, all-day events, and a timeline
  that scrolls to the current time with a "now" line.
- Shows the last copy of the day instantly, then refreshes in the background.
- Go to any day with the previous and next buttons, the week strip, or the month picker (click the date).
- Click an event to see its full title, time and length, location, and free/busy status,
  and whether it's recurring, online, or private.
- Read-only. LilCalendar can't create, change, or delete events.
- Follows Windows dark, light, and high-contrast themes, text scaling, and keyboard navigation.
- One copy at a time: clicking the taskbar icon again brings the open window forward.

## Requirements

- Windows 10 or Windows 11, x64 or Arm64.
- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build it.
- An Outlook calendar (Microsoft 365 or Outlook.com) that you can publish as an ICS link
  (see [Connect your calendar](#connect-your-calendar)).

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

## Connect your calendar

LilCalendar reads a calendar that you publish from Outlook as an ICS (iCalendar) link. There's no
sign-in, no app registration, and no administrator approval.

1. Open [Outlook on the web](https://outlook.office.com/calendar) (or the new Outlook for Windows) and
   go to **Settings** (gear icon) > **Calendar** > **Shared calendars**.
2. Under **Publish a calendar**, choose your calendar and the level of detail:
   - **Can view titles and locations** shows what LilCalendar needs.
   - **Can view all details** also includes event descriptions.
   - **Can view when I'm busy** shows only busy blocks, without titles.
3. Select **Publish**, then select the **ICS** link and choose **Copy link**.
4. In LilCalendar, open the **⋯** menu > **Connection settings…**, paste the link, and select **Save**.

Things to know:

- **Anyone who has the link can read your calendar.** Don't share it. To revoke it, go back to
  **Shared calendars** and select **Reset links** or **Unpublish**, then paste the new link into
  LilCalendar.
- Some organizations turn off calendar publishing. If **Publish a calendar** is missing, or the link
  doesn't work, ask your IT administrator.
- Outlook updates the published calendar on its own schedule, so new or changed events can take a while
  (sometimes 30 minutes or more) to appear.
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
`LilCalendar.exe --sample`. Sample data never touches your calendar link or cached calendar.

To see how errors look, use `--sample-fail=offline`, `busy`, `denied`, or `error`.

## Privacy

- LilCalendar talks only to the address in your calendar link. There's no telemetry.
- The link is stored in `%LOCALAPPDATA%\LilCalendar\settings.json`, encrypted with Windows Data
  Protection so that only your Windows account can read it. It's never written to the log.
- It keeps a copy of nearby days (about a week back and two weeks ahead) so it can open instantly and
  work offline. The copy is in `%LOCALAPPDATA%\LilCalendar\cache`, also encrypted with Windows Data
  Protection.
- A diagnostic log, `lilcalendar.log`, records what happened (for example, "refresh failed: offline")
  but never event details.
- Changing or removing the link deletes the cached copy of the old calendar.

Set the `LILCALENDAR_HOME` environment variable to keep settings, cache, and log somewhere else.

## Troubleshooting

| Message | What to do |
|---|---|
| "Calendar link doesn't work" | The link was reset or unpublished. Publish again, copy the new ICS link, and paste it in **Connection settings**. |
| "That link didn't return a calendar" | You may have copied the HTML link. Copy the **ICS** link instead. |
| "You're offline" | LilCalendar shows the cached copy when it has one. Days you haven't viewed recently need a connection. |
| An event is missing or out of date | Outlook can take a while to update the published calendar. Press F5 later. |

For more detail, look in `%LOCALAPPDATA%\LilCalendar\lilcalendar.log`.
## Building and testing

```powershell
dotnet build LilCalendar.slnx
dotnet test tests\LilCalendar.Core.Tests
dotnet run --project src\LilCalendar -- --sample
```

The solution has three projects:

- `src\LilCalendar.Core`: calendar model, day layout, caching, and the ICS feed reader (Ical.Net).
- `src\LilCalendar`: the WPF app and settings.
- `tests\LilCalendar.Core.Tests`: unit tests.

## License

[MIT](LICENSE)

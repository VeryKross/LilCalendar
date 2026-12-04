# LilCalendar

Your Outlook calendar for today, one click away.

LilCalendar is a small, fast, read-only Windows app. Pin it to the taskbar, click it, and today's
schedule is on screen. It's a replacement for the day-at-a-glance view of the Windows **Calendar** app
(part of Mail and Calendar), which Microsoft is retiring.

![LilCalendar showing a day of sample events](docs/screenshot.png)

## Features

- **Opens straight to today.** A date header, a week strip, all-day events, and an hour-by-hour timeline
  that scrolls to the current time and marks it with a "now" line.
- **Instant.** Shows the last copy of the day right away, then refreshes in the background. Works
  offline for days you've looked at recently.
- **Any day.** Previous and next buttons, a week strip, and a month picker.
- **Event details.** Click an event for its full title, time, location, free/busy status, and whether
  it's recurring, online, or private.
- **Smooth scrolling** with the mouse wheel, touchpad, or touchscreen.
- **Fits in.** Follows Windows dark and light mode, contrast themes, text size, and keyboard navigation.
- **Private.** Talks only to your calendar's published link. No telemetry, no account sign-in.
- **Read-only.** LilCalendar can't create, change, or delete events.

## How it works

LilCalendar doesn't sign in to Microsoft 365. Instead, you [publish your calendar from
Outlook](https://support.microsoft.com/office/share-your-calendar-in-outlook-on-the-web-7ecef8ae-139c-40d9-bae2-a23977ee58d5)
as an ICS (iCalendar) link and paste that link into LilCalendar. It needs no app registration and no
administrator approval, so it works even where an organization requires admin consent for new apps,
as long as it allows calendar publishing.

The tradeoff: anyone with the link can read your calendar, so keep it private. Also, Outlook updates
published calendars on its own schedule, so changes can take a while to show up.

## Quick start

You need Windows 10 or 11 (x64 or Arm64) and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/VeryKross/LilCalendar.git
cd LilCalendar
.\scripts\Install.ps1 -Launch
```

The script builds LilCalendar and installs it for your Windows account in
`%LOCALAPPDATA%\Programs\LilCalendar`. It doesn't need administrator rights. Then:

1. Open **Start**, right-click **LilCalendar**, and choose **Pin to taskbar**.
2. In Outlook on the web, go to **Settings** > **Calendar** > **Shared calendars**, publish your
   calendar, and copy the **ICS** link.
3. In LilCalendar, choose **⋯** > **Connection settings…**, paste the link, and select **Save**.

The [user guide](docs/user-guide.md) covers each step in detail, plus updating, uninstalling, privacy,
and troubleshooting.

## Documentation

- [User guide](docs/user-guide.md)
  - [Install](docs/user-guide.md#install)
  - [Connect your calendar](docs/user-guide.md#connect-your-calendar)
  - [Use LilCalendar](docs/user-guide.md#use-lilcalendar) (including keyboard shortcuts)
  - [Update or uninstall](docs/user-guide.md#update-or-uninstall)
  - [Privacy and data](docs/user-guide.md#privacy-and-data)
  - [Troubleshooting](docs/user-guide.md#troubleshooting)

## Building from source

```powershell
dotnet build LilCalendar.slnx
dotnet test LilCalendar.slnx
dotnet run --project src\LilCalendar -- --sample
```

`--sample` shows made-up events, so you can try the app without a calendar link. To see how errors
look, use `--sample-fail=offline`, `busy`, `denied`, or `error`. Set `LILCALENDAR_HOME` to a folder to
keep settings, cache, and log out of your real profile while developing.

| Project | Contents |
|---|---|
| `src\LilCalendar.Core` | Calendar model, day layout, encrypted day cache, and the ICS reader ([Ical.Net](https://github.com/ical-org/ical.net) and [NodaTime](https://nodatime.org/)). No UI. |
| `src\LilCalendar` | The WPF app: window, view models, controls, settings, and theming. |
| `tests\LilCalendar.Core.Tests` | xUnit tests for the core library. |
| `scripts\Install.ps1` | Per-user installer and uninstaller. |
| `tools\New-AppIcon.ps1` | Regenerates the app icon. |

## Contributing

Issues and pull requests are welcome. For a bug, include your Windows version and the relevant lines
from `%LOCALAPPDATA%\LilCalendar\lilcalendar.log` (the log never contains event details or your
calendar link). Before opening a pull request, make sure `dotnet build` has no warnings and
`dotnet test` passes.

## License

[MIT](LICENSE)

LilCalendar is an independent project. It isn't affiliated with or endorsed by Microsoft. Outlook,
Microsoft 365, and Windows are trademarks of the Microsoft group of companies.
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
- **Gets out of the way.** Closes when you switch to another app, so the next open starts on today with
  fresh data. You can turn this off in the **⋯** menu.
- **Any day.** Previous and next buttons, a week strip, and a month picker.
- **Event details.** Click an event for its full title, time, location, free/busy status, and whether
  it's recurring, online, or private.
- **Smooth scrolling** with the mouse wheel, touchpad, or touchscreen.
- **Fits in.** Follows Windows dark and light mode, contrast themes, text size, and keyboard navigation.
- **Tells you about updates.** A dot on the **⋯** menu when a new version is out. Your version number is
  in the menu and in **About**.
- **Private.** Talks only to your calendar's published link, plus a daily check on GitHub for a new
  version that you can turn off. No telemetry, no account sign-in.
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

You need Windows 10 or 11 on an x64 or Arm64 PC. Nothing else; the download includes .NET.

1. From the [latest release](https://github.com/VeryKross/LilCalendar/releases/latest), download
   `LilCalendar-<version>-win-x64.zip`, or `LilCalendar-<version>-win-arm64.zip` for a PC with an Arm
   processor.
2. Extract the zip, open a terminal in the extracted folder, and run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Launch
   ```

   This installs LilCalendar for your Windows account in `%LOCALAPPDATA%\Programs\LilCalendar` and
   starts it. It doesn't need administrator rights.
3. Open **Start**, right-click **LilCalendar**, and choose **Pin to taskbar**.
4. In Outlook on the web, go to **Settings** > **Calendar** > **Shared calendars**, publish your
   calendar, and copy the **ICS** link.
5. In LilCalendar, choose **⋯** > **Connection settings…**, paste the link, and select **Save**.

The [user guide](docs/user-guide.md) covers each step in detail, plus building from source, updating,
uninstalling, privacy, and troubleshooting.

## Documentation

- [User guide](docs/user-guide.md)
  - [Install](docs/user-guide.md#install)
  - [Connect your calendar](docs/user-guide.md#connect-your-calendar)
  - [Use LilCalendar](docs/user-guide.md#use-lilcalendar) (including keyboard shortcuts)
  - [Update or uninstall](docs/user-guide.md#update-or-uninstall)
  - [Privacy and data](docs/user-guide.md#privacy-and-data)
  - [Troubleshooting](docs/user-guide.md#troubleshooting)

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). To build, install, and
start your own copy:

```powershell
git clone https://github.com/VeryKross/LilCalendar.git
cd LilCalendar
.\scripts\Install.ps1 -Launch
```

For development:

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
| `scripts\Install.ps1` | Per-user installer and uninstaller. Ships in the release zips too. |
| `scripts\Package.ps1` | Builds the release zips. |
| `.github\workflows\build.yml` | Builds and tests every push and pull request, and publishes releases. |
| `tools\New-AppIcon.ps1` | Regenerates the app icon. |

## Versions and releases

Every build is numbered `1.0.<n>`, where `<n>` is the number of commits in the history. Each commit gets
a higher number, and local and CI builds of the same commit get the same one. The version appears in the
**⋯** menu and in **About LilCalendar**, and is stamped on `LilCalendar.exe`. To start a new series, such
as 1.1 or 2.0, change `LilCalendarVersionPrefix` in `Directory.Build.props`.

To publish a release:

1. In GitHub, open **Actions** > **Build** > **Run workflow**, keep the `main` branch, and select **Run
   workflow**. Check **prerelease** for a release that the in-app update check ignores.
2. After the build and tests pass, the workflow builds self-contained x64 and Arm64 zips with
   `scripts\Package.ps1`, tags the commit `v1.0.<n>`, and publishes a release with install instructions
   and the commit messages since the previous release.

Each commit can be released only once. Installed copies find the new release within a day. To try the
zips before publishing, run `.\scripts\Package.ps1`; they're saved in `artifacts\release`.

The update check looks for releases in the repository the app was built from: the one running the
workflow, or `LilCalendarRepository` in `Directory.Build.props` for local builds. Forks that publish their
own releases should change that property.

## Contributing

Issues and pull requests are welcome. For a bug, include your Windows version, the LilCalendar version
(**⋯** > **About LilCalendar…**), and the relevant lines from `%LOCALAPPDATA%\LilCalendar\lilcalendar.log`
(the log never contains event details or your calendar link). Before opening a pull request, make sure
`dotnet build` has no warnings and `dotnet test` passes.

## License

[MIT](LICENSE)

LilCalendar is an independent project. It isn't affiliated with or endorsed by Microsoft. Outlook,
Microsoft 365, and Windows are trademarks of the Microsoft group of companies.
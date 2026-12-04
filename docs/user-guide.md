# LilCalendar user guide

This guide covers installing LilCalendar, connecting it to your Outlook calendar, and everyday use.

- [Install](#install)
- [Connect your calendar](#connect-your-calendar)
- [Use LilCalendar](#use-lilcalendar)
- [Update or uninstall](#update-or-uninstall)
- [Privacy and data](#privacy-and-data)
- [Troubleshooting](#troubleshooting)

## Install

There are two ways to install LilCalendar. Both install it for your Windows account only, and neither
needs administrator rights.

- [Download a release](#download-a-release) (recommended). Nothing else to install.
- [Build from source](#build-from-source). Needs the .NET 10 SDK.

Then [pin it to the taskbar](#pin-it-to-the-taskbar).

### Download a release

You need Windows 10 or Windows 11, on an x64 or Arm64 PC. The download includes everything LilCalendar
needs, including .NET.

1. Find out which kind of processor your PC has. Open **Settings** > **System** > **About** and look at
   **System type**. "x64-based processor" means you need the **win-x64** download, and "ARM-based
   processor" means **win-arm64**.
2. Go to the [latest release](https://github.com/VeryKross/LilCalendar/releases/latest) and, under
   **Assets**, download `LilCalendar-<version>-win-x64.zip` or `LilCalendar-<version>-win-arm64.zip`.
3. Right-click the downloaded zip, choose **Extract All**, and select **Extract**.
4. In the extracted folder, right-click an empty area and choose **Open in Terminal**. (On Windows 10,
   hold Shift, right-click, and choose **Open PowerShell window here**.)
5. Run:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Launch
   ```

   `-ExecutionPolicy Bypass` lets this one script run even though it came from the internet. It doesn't
   change any Windows settings.

The script:

1. Copies LilCalendar to `%LOCALAPPDATA%\Programs\LilCalendar` (about 150 MB).
2. Clears the "downloaded from the internet" mark from the copied files, so Windows doesn't warn you when
   LilCalendar starts.
3. Adds **LilCalendar** to the Start menu.
4. Starts it (because of `-Launch`).

Afterward, you can delete the zip and the extracted folder.

| Option | What it does |
|---|---|
| `-Launch` | Starts LilCalendar after installing. |
| `-Destination <folder>` | Installs somewhere other than `%LOCALAPPDATA%\Programs\LilCalendar`. |
| `-NoShortcut` | Skips the Start menu shortcut. |

#### If Windows warns you

LilCalendar isn't code-signed, so Windows doesn't know who made it.

- If **Windows protected your PC** (Microsoft Defender SmartScreen) appears when LilCalendar starts,
  select **More info** > **Run anyway**. This shouldn't happen when you install with `Install.ps1`.
- If **Smart App Control** is on (Windows 11, under **Windows Security** > **App & browser control**), it
  may block LilCalendar. Smart App Control doesn't allow exceptions for individual apps.
- Work and school PCs may only allow approved apps. If LilCalendar is blocked, ask your IT department.

### Build from source

You need Windows 10 or Windows 11, on an x64 or Arm64 PC, and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Installing the SDK may need administrator
rights. If it does and you can't get them, [download a release](#download-a-release) instead.

To check whether the SDK is already installed, open PowerShell and run:

```powershell
dotnet --list-sdks
```

Any version that starts with `10.` or later works.

#### 1. Get the code

Either clone the repository:

```powershell
git clone https://github.com/VeryKross/LilCalendar.git
cd LilCalendar
```

Or, on the GitHub page, choose **Code** > **Download ZIP**, extract it, and open PowerShell in the
extracted folder. Files downloaded as a ZIP are marked as coming from the internet, so unblock them
first:

```powershell
Get-ChildItem -Recurse | Unblock-File
```

#### 2. Run the installer

```powershell
.\scripts\Install.ps1 -Launch
```

The script:

1. Builds a Release copy of LilCalendar for your PC's processor.
2. Copies it to `%LOCALAPPDATA%\Programs\LilCalendar`.
3. Adds **LilCalendar** to the Start menu.
4. Starts it (because of `-Launch`).

If PowerShell says that running scripts is disabled, run this instead:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Install.ps1 -Launch
```

The app is small (about 5 MB) when the .NET 10 Desktop Runtime is installed on the PC. Otherwise the
script bundles the runtime with the app (about 150 MB) so that it runs anywhere. To choose yourself,
add `-FrameworkDependent` or `-SelfContained`.

| Option | What it does |
|---|---|
| `-Launch` | Starts LilCalendar after installing. |
| `-Destination <folder>` | Installs somewhere other than `%LOCALAPPDATA%\Programs\LilCalendar`. |
| `-Runtime win-x64` or `win-arm64` | Builds for a specific processor type. |
| `-FrameworkDependent` | Uses the shared .NET 10 Desktop Runtime (smaller). |
| `-SelfContained` | Bundles the .NET runtime (larger, no runtime needed). |
| `-NoShortcut` | Skips the Start menu shortcut. |

### Pin it to the taskbar

Open **Start**, find **LilCalendar**, right-click it, and choose **Pin to taskbar**. (Windows doesn't let
apps pin themselves.) If you're replacing the old Windows Calendar app, unpin that one and drag
LilCalendar into its place.

## Connect your calendar

LilCalendar reads a calendar that you publish from Outlook as an ICS (iCalendar) link. It works with
Microsoft 365 work or school accounts and with Outlook.com. There's no sign-in, no app registration, and
no administrator approval.

### Get the ICS link

1. Open [Outlook on the web](https://outlook.office.com/calendar) (for Outlook.com, use
   [outlook.live.com](https://outlook.live.com/calendar)), or the new Outlook for Windows.
2. Go to **Settings** (gear icon) > **Calendar** > **Shared calendars**.
3. Under **Publish a calendar**, choose your calendar and how much detail to share:
   - **Can view titles and locations**: recommended. Shows what LilCalendar displays.
   - **Can view all details**: also includes event descriptions.
   - **Can view when I'm busy**: busy blocks only, without titles.
4. Select **Publish**.
5. Select the **ICS** link (not the HTML link) and choose **Copy link**.

### Paste it into LilCalendar

1. In LilCalendar, select the **⋯** (More options) button in the top-right corner.
2. Choose **Connection settings…**.
3. Paste the link and select **Save**.

LilCalendar loads your day right away. Links that start with `webcal://` work too.

### Keep the link private

**Anyone who has the link can read your calendar.** LilCalendar stores it encrypted, but don't share it
or paste it anywhere public. If it leaks, go back to **Shared calendars**, select **Reset links** (or
**Unpublish** and publish again), and paste the new ICS link into LilCalendar.

### Good to know

- Some organizations turn off calendar publishing. If **Publish a calendar** is missing, or the link
  doesn't work, ask your IT administrator.
- Outlook refreshes the published calendar on its own schedule. New or changed events can take a while
  (sometimes 30 minutes or more) to show up in LilCalendar.
- To disconnect, open **Connection settings…**, clear the box, and select **Save**.

## Use LilCalendar

Click LilCalendar on the taskbar and today's schedule appears. It shows the last copy of the day
immediately, then checks for changes in the background.

![LilCalendar window](screenshot.png)

From top to bottom, the window shows:

- **Date header**: the day you're looking at. Click it to open the month picker. **Today**, **<**, and
  **>** are on the right.
- **Week strip**: the seven days of the current week. Click a day to go to it. The small arrows at either
  side move a week at a time.
- **All day**: all-day events. If there are more than fit, select **+N more** to show them all.
- **Timeline**: the day hour by hour, with a line marking the current time. When you open LilCalendar,
  or come back to today, it scrolls to the current time.
- **Status bar**: when the calendar was last updated, or what went wrong and how to fix it.

### See event details

Click an event to see its full title, time and length, location, and free/busy status, and whether it's
recurring, an online meeting, or private. Press **Esc** or select **×** to close the details.

LilCalendar is read-only. To create, change, or respond to events, use Outlook.

### Scroll the timeline

Scroll with the mouse wheel, a touchpad, a touchscreen, or the scroll bar. Scrolling is smooth and
follows your touchpad gesture, with a small bounce at the start and end of the day. If you've turned off
**Animation effects** in Windows settings (**Accessibility** > **Visual effects**), LilCalendar scrolls
without animation.

### Go to another day

- **<** and **>** in the header: previous or next day.
- The week strip: any day this week; the small arrows move a week at a time.
- The month picker: click the date heading (or press **Ctrl+G**), then pick a day. The arrows in the
  picker change the month.
- **Today**: back to today.

### Keyboard shortcuts

| Keys | Action |
|---|---|
| Ctrl+Left / Ctrl+Right | Previous or next day |
| Ctrl+Shift+Left / Ctrl+Shift+Right | Previous or next week |
| Alt+T | Today |
| Ctrl+G | Open the month picker |
| Arrow keys (in the picker) | Move by a day or a week |
| Page Up / Page Down (in the picker) | Previous or next month |
| Enter or Space (in the picker) | Go to the selected day |
| F5 | Refresh |
| Esc | Close event details, then the picker, then the window |
| Tab / Shift+Tab | Move between controls |

### Closing automatically

Like the original Windows Calendar, LilCalendar closes when you switch to another app, minimize it, or
click its taskbar icon while it's open. The next time you open it, it starts on today, scrolled to the
current time, with fresh data.

It stays open while you use its own menus, the month picker, **About**, or **Connection settings**, and
until you've connected a calendar, so you can copy your link from a browser.

To keep LilCalendar open instead, choose **⋯** > **Close automatically** to clear the check mark.
Choose it again to turn closing back on.

### Refreshing

LilCalendar checks for changes every time it opens. If you keep it open, it also checks every few
minutes, and when you switch back to it after a minute or more. Press **F5**, or choose **⋯** >
**Refresh**, to check now.

### Window and appearance

- LilCalendar remembers its size and opens on the monitor where your mouse pointer is.
- Only one copy runs at a time. Opening LilCalendar again, for example from the Start menu, brings the
  open window forward.
- It follows Windows dark and light mode, contrast themes, and the **Text size** setting.

### Try it with sample data

To look around without connecting a calendar, choose **⋯** > **Show sample data**. Choose it again to
go back to your calendar. Sample data never touches your link or your cached calendar.

You can also start the app with sample data from PowerShell:

```powershell
& "$env:LOCALAPPDATA\Programs\LilCalendar\LilCalendar.exe" --sample
```

## Update or uninstall

### Check your version

Select **⋯**. Your version number appears next to **About LilCalendar…**. Choose that item to open the
About window, which also tells you whether a newer version is out.

Versions are numbered `1.0.<n>`, and `<n>` goes up with every change, so a higher number is newer. A copy
built from source without git, such as from **Code** > **Download ZIP**, is numbered `1.0.0`.

### Find out about updates

Once a day, LilCalendar asks GitHub whether a newer release is out. It checks in the background, a little
after it starts, so it never slows down opening. When a newer version is available:

- A small dot appears on the **⋯** button.
- The **⋯** menu shows **Download update**, with the new version number.
- The About window says "Version *x* is available." and shows a **Download version *x*** button.

**Download update** opens the release page in your browser. Then follow [Update](#update). LilCalendar
never downloads or installs anything by itself.

To check right away, open **⋯** > **About LilCalendar…** and select **Check now**. To stop the daily
check, clear **Check for updates automatically** in the same window; **Check now** still works.
LilCalendar doesn't offer prereleases.

### Update

- **If you downloaded a release:** download the new zip and install it the same way as before (see
  [Download a release](#download-a-release)).
- **If you built from source:** get the latest code (`git pull`, or download the ZIP again) and run
  `.\scripts\Install.ps1`.

The installer closes a running copy of LilCalendar, replaces the program files, and keeps your settings,
cached days, and taskbar pin.

### Uninstall

If you downloaded a release, the installer is also in the install folder. Run this in PowerShell:

```powershell
# Keeps your settings and cached days
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\LilCalendar\Install.ps1" -Uninstall

# Also removes settings, the saved link, and cached days
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\LilCalendar\Install.ps1" -Uninstall -RemoveData
```

If you built from source, run this in the folder with the code instead:

```powershell
.\scripts\Install.ps1 -Uninstall              # Keeps your settings and cached days
.\scripts\Install.ps1 -Uninstall -RemoveData  # Also removes settings, the saved link, and cached days
```

LilCalendar isn't listed in **Settings** > **Apps**, so uninstall it with the script. If you pinned it,
unpin it from the taskbar afterward. If you published your calendar only for LilCalendar, you can also
unpublish it in Outlook (**Settings** > **Calendar** > **Shared calendars**).

## Privacy and data

- LilCalendar connects to the address in your calendar link and, once a day, to GitHub
  (`api.github.com`) to check for a newer version. The update check sends only LilCalendar's version
  number, nothing about you or your calendar. Like any website, GitHub sees your IP address. You can turn
  the check off; see [Find out about updates](#find-out-about-updates). There's no telemetry and no other
  network traffic.
- Your link is stored in `%LOCALAPPDATA%\LilCalendar\settings.json`, encrypted with Windows Data
  Protection so that only your Windows account on this PC can read it. It's never written to the log.
  The same file records your window size, whether **Close automatically** is on, and when LilCalendar
  last checked for updates.
- To open instantly and work offline, LilCalendar keeps a copy of nearby days (about a week back and two
  weeks ahead) in `%LOCALAPPDATA%\LilCalendar\cache`, also encrypted with Windows Data Protection.
- Changing or removing the link deletes the cached copy of the old calendar.
- The diagnostic log, `%LOCALAPPDATA%\LilCalendar\lilcalendar.log`, records what happened (for example,
  "refresh failed: offline") but never event titles, locations, or your link.

To keep settings, cache, and log somewhere else, set the `LILCALENDAR_HOME` environment variable to a
folder before starting LilCalendar.

## Troubleshooting

| What you see | What to do |
|---|---|
| "Connect your calendar" | No link is saved yet. See [Connect your calendar](#connect-your-calendar). |
| "Calendar link doesn't work" | The link was reset or unpublished. Publish again, copy the new ICS link, and paste it in **Connection settings…** (or select **Fix link**). |
| "That link didn't return a calendar" | You may have copied the HTML link. Copy the **ICS** link instead. |
| "You're offline" | LilCalendar shows the cached copy when it has one. Days you haven't viewed recently need a connection. |
| An event is missing or out of date | Outlook can take a while to update the published calendar. Press F5 later. |
| Events show only as "Busy", without titles | The calendar was published with **Can view when I'm busy**. Publish with **Can view titles and locations** instead. |
| The installer says scripts are disabled | Run it as `powershell -ExecutionPolicy Bypass -File .\Install.ps1` (from source, `.\scripts\Install.ps1`). |
| "This download is for ARM64 PCs" | Download the **win-x64** zip instead. |
| "LilCalendar is already installed in …" | You ran the installer in the install folder. To update, run `Install.ps1` from the folder where you extracted a newer download. |
| "Windows protected your PC", or LilCalendar is blocked | See [If Windows warns you](#if-windows-warns-you). |
| "Couldn't check for updates" in the About window | LilCalendar couldn't reach GitHub. It tries again later, or select **Check now**. Some networks block `api.github.com`. |
| The installer can't find `dotnet` | You're building from source. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and open a new PowerShell window, or [download a release](#download-a-release) instead. |

For more detail, look in `%LOCALAPPDATA%\LilCalendar\lilcalendar.log`. If you report a problem, the log
is safe to share; it doesn't contain event details or your link.

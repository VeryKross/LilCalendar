#Requires -Version 5.1
<#
.SYNOPSIS
    Builds LilCalendar and installs it for the current user.

.DESCRIPTION
    Publishes a Release build, copies it to %LOCALAPPDATA%\Programs\LilCalendar, and adds a Start
    menu shortcut. No administrator rights are needed. Your settings and cached days live in
    %LOCALAPPDATA%\LilCalendar and are kept.

    When the .NET 10 Desktop Runtime is installed, the app uses it (about 5 MB, and Microsoft Update
    keeps the runtime patched). Otherwise the runtime is bundled with the app (about 150 MB).

    After installing, open Start, find LilCalendar, right-click it, and choose "Pin to taskbar".

.PARAMETER Destination
    Folder to install into. Defaults to %LOCALAPPDATA%\Programs\LilCalendar.

.PARAMETER Runtime
    Target runtime: win-x64 or win-arm64. Defaults to the architecture of this PC.

.PARAMETER FrameworkDependent
    Always use the shared .NET 10 Desktop Runtime, even if it isn't detected.

.PARAMETER SelfContained
    Always bundle the .NET runtime with the app.

.PARAMETER NoShortcut
    Skip creating the Start menu shortcut.

.PARAMETER Launch
    Start LilCalendar when installation finishes.

.PARAMETER Uninstall
    Remove the installed app and its Start menu shortcut. Add -RemoveData to also delete settings,
    the saved calendar link, and cached days.

.EXAMPLE
    .\scripts\Install.ps1 -Launch

.EXAMPLE
    .\scripts\Install.ps1 -Uninstall -RemoveData
#>
[CmdletBinding()]
param(
    [string] $Destination = (Join-Path $env:LOCALAPPDATA 'Programs\LilCalendar'),
    [ValidateSet('win-x64', 'win-arm64')]
    [string] $Runtime,
    [switch] $FrameworkDependent,
    [switch] $SelfContained,
    [switch] $NoShortcut,
    [switch] $Launch,
    [switch] $Uninstall,
    [switch] $RemoveData
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src\LilCalendar\LilCalendar.csproj'
$exeName = 'LilCalendar.exe'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'LilCalendar.lnk'
$dataDirectory = Join-Path $env:LOCALAPPDATA 'LilCalendar'

function Stop-InstalledApp {
    $installedExe = [IO.Path]::GetFullPath((Join-Path $Destination $exeName))
    $running = Get-Process -Name 'LilCalendar' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and [string]::Equals($_.Path, $installedExe, [StringComparison]::OrdinalIgnoreCase) }

    foreach ($process in $running) {
        Write-Host "Closing the running copy of LilCalendar (PID $($process.Id))..."
        [void] $process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) {
            $process.Kill()
            [void] $process.WaitForExit(5000)
        }
    }
}

function Assert-SafeDestination {
    if (-not (Test-Path $Destination)) { return }

    $existing = @(Get-ChildItem -LiteralPath $Destination -Force)
    if ($existing.Count -gt 0 -and -not (Test-Path (Join-Path $Destination $exeName))) {
        throw "'$Destination' already contains files that aren't LilCalendar. Choose an empty folder with -Destination."
    }
}

if ($Uninstall) {
    Assert-SafeDestination
    Stop-InstalledApp

    if (Test-Path $shortcutPath) {
        Remove-Item -LiteralPath $shortcutPath -Force
        Write-Host "Removed $shortcutPath"
    }
    if (Test-Path $Destination) {
        Remove-Item -LiteralPath $Destination -Recurse -Force
        Write-Host "Removed $Destination"
    }
    if ($RemoveData -and (Test-Path $dataDirectory)) {
        Remove-Item -LiteralPath $dataDirectory -Recurse -Force
        Write-Host "Removed $dataDirectory"
    }
    Write-Host 'LilCalendar is uninstalled. If you pinned it, unpin it from the taskbar.'
    return
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK is required to build LilCalendar. Install the .NET 10 SDK from https://dot.net and try again.'
}
if ($FrameworkDependent -and $SelfContained) {
    throw 'Choose either -FrameworkDependent or -SelfContained, not both.'
}

$architecture = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
$nativeRuntime = if ($architecture -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
if (-not $Runtime) { $Runtime = $nativeRuntime }

if (-not $FrameworkDependent -and -not $SelfContained) {
    # dotnet --list-runtimes only reports runtimes for this PC's own architecture.
    $hasDesktopRuntime = $Runtime -eq $nativeRuntime -and
        [bool] (& dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App 10\.' })
    $FrameworkDependent = $hasDesktopRuntime
}

Assert-SafeDestination

$staging = Join-Path $repoRoot "artifacts\publish\$Runtime"
if (Test-Path $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }

# ReadyToRun is used only for self-contained builds; framework-dependent ReadyToRun builds crashed
# at startup in testing (SDK 11.0.100 with the 10.0.15 runtime), and without it they start just as fast.
$publishOptions = if ($FrameworkDependent) {
    Write-Host "Building LilCalendar for $Runtime using the shared .NET 10 Desktop Runtime..."
    @('--self-contained', 'false')
} else {
    Write-Host "Building LilCalendar for $Runtime with the .NET runtime bundled..."
    @('--self-contained', 'true', '-p:PublishReadyToRun=true')
}

& dotnet publish $project `
    --configuration Release `
    --runtime $Runtime `
    --output $staging `
    --nologo `
    -p:DebugType=none `
    @publishOptions
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

Stop-InstalledApp

if (Test-Path $Destination) {
    Get-ChildItem -LiteralPath $Destination -Force | Remove-Item -Recurse -Force
} else {
    New-Item -ItemType Directory -Path $Destination | Out-Null
}
Copy-Item -Path (Join-Path $staging '*') -Destination $Destination -Recurse -Force
$installedExe = Join-Path $Destination $exeName
Write-Host "Installed to $Destination"

if (-not $NoShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $installedExe
    $shortcut.WorkingDirectory = $Destination
    $shortcut.IconLocation = "$installedExe,0"
    $shortcut.Description = 'Your day at a glance'
    $shortcut.Save()
    [void] [Runtime.InteropServices.Marshal]::ReleaseComObject($shell)
    Write-Host "Added Start menu shortcut: $shortcutPath"
}

Write-Host ''
Write-Host 'Next steps:'
Write-Host '  1. Open Start, find LilCalendar, right-click it, and choose "Pin to taskbar".'
Write-Host '  2. In LilCalendar, open the ... menu > Connection settings and paste your published calendar''s ICS link.'
Write-Host '     See docs\user-guide.md for how to get the link.'

if ($Launch) {
    Start-Process -FilePath $installedExe -WorkingDirectory $Destination
}

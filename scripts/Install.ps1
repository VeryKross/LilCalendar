#Requires -Version 5.1
<#
.SYNOPSIS
    Installs LilCalendar for the current user.

.DESCRIPTION
    Copies LilCalendar to %LOCALAPPDATA%\Programs\LilCalendar and adds a Start menu shortcut. No
    administrator rights are needed. Your settings and cached days live in %LOCALAPPDATA%\LilCalendar
    and are kept.

    Run it from either of these:

    - A release download. Extract the zip from the GitHub Releases page and run Install.ps1 from the
      extracted folder; it installs the app that came in the zip. No .NET SDK is needed.
    - A clone of the repository. It builds a Release version first, which needs the .NET 10 SDK. When
      the .NET 10 Desktop Runtime is installed, the app uses it (about 5 MB, and Microsoft Update keeps
      the runtime patched). Otherwise the runtime is bundled with the app (about 150 MB).

    After installing, open Start, find LilCalendar, right-click it, and choose "Pin to taskbar".

.PARAMETER Destination
    Folder to install into. Defaults to %LOCALAPPDATA%\Programs\LilCalendar.

.PARAMETER Runtime
    Target runtime when building from source: win-x64 or win-arm64. Defaults to the architecture of
    this PC.

.PARAMETER FrameworkDependent
    When building from source, always use the shared .NET 10 Desktop Runtime, even if it isn't detected.

.PARAMETER SelfContained
    When building from source, always bundle the .NET runtime with the app.

.PARAMETER NoShortcut
    Skip creating the Start menu shortcut.

.PARAMETER Launch
    Start LilCalendar when installation finishes.

.PARAMETER Uninstall
    Remove the installed app and its Start menu shortcut. Add -RemoveData to also delete settings,
    the saved calendar link, and cached days.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Launch

    Installs from an extracted release download and starts LilCalendar.

.EXAMPLE
    .\scripts\Install.ps1 -Launch

    Builds from a clone of the repository, installs, and starts LilCalendar.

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
$exeName = 'LilCalendar.exe'
# A release download has the app next to this script; a clone of the repository builds it from source.
$prebuilt = Test-Path (Join-Path $PSScriptRoot $exeName)
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src\LilCalendar\LilCalendar.csproj'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'LilCalendar.lnk'
$dataDirectory = Join-Path $env:LOCALAPPDATA 'LilCalendar'
$userGuide = 'https://github.com/VeryKross/LilCalendar/blob/main/docs/user-guide.md'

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

function Get-ExeArchitecture([string] $path) {
    $stream = [IO.File]::OpenRead($path)
    try {
        $reader = New-Object IO.BinaryReader $stream
        $stream.Position = 0x3C
        $stream.Position = $reader.ReadInt32() + 4
        switch ($reader.ReadUInt16()) {
            0x8664 { return 'AMD64' }
            0xAA64 { return 'ARM64' }
            default { return 'unknown' }
        }
    } finally {
        $stream.Dispose()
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

$architecture = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }

if ($prebuilt) {
    $staging = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')
    if ([string]::Equals($staging, [IO.Path]::GetFullPath($Destination).TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) {
        throw "LilCalendar is already installed in '$Destination'. To update it, run Install.ps1 from the folder of a newer download."
    }
    if ($Runtime -or $FrameworkDependent -or $SelfContained) {
        Write-Warning 'This is a prebuilt download, so -Runtime, -FrameworkDependent, and -SelfContained are ignored.'
    }

    $exeArchitecture = Get-ExeArchitecture (Join-Path $staging $exeName)
    if ($exeArchitecture -eq 'ARM64' -and $architecture -ne 'ARM64') {
        throw 'This download is for ARM64 PCs. Download the win-x64 zip instead.'
    }
    if ($exeArchitecture -eq 'AMD64' -and $architecture -eq 'ARM64') {
        Write-Warning 'This download is for x64 PCs. It works on this ARM64 PC, but the win-arm64 zip starts faster.'
    }

    $info = (Get-Item -LiteralPath (Join-Path $staging $exeName)).VersionInfo
    Write-Host "Installing LilCalendar $($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)..."
    Assert-SafeDestination
} else {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw 'The .NET SDK is required to build LilCalendar. Install the .NET 10 SDK from https://dot.net, or download a prebuilt release instead.'
    }
    if ($FrameworkDependent -and $SelfContained) {
        throw 'Choose either -FrameworkDependent or -SelfContained, not both.'
    }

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
}

Stop-InstalledApp

if (Test-Path $Destination) {
    Get-ChildItem -LiteralPath $Destination -Force | Remove-Item -Recurse -Force
} else {
    New-Item -ItemType Directory -Path $Destination | Out-Null
}
Copy-Item -Path (Join-Path $staging '*') -Destination $Destination -Recurse -Force
if ($prebuilt) {
    # Files extracted from a downloaded zip are marked as coming from the internet. You chose to
    # install them, so clear the mark; otherwise Windows may warn you when LilCalendar starts.
    Get-ChildItem -LiteralPath $Destination -Recurse -File | Unblock-File
}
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
Write-Host "     The user guide shows how to get the link: $userGuide"

if ($Launch) {
    Start-Process -FilePath $installedExe -WorkingDirectory $Destination
}

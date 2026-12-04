#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the zips that are attached to a LilCalendar release.

.DESCRIPTION
    For each runtime, publishes a self-contained Release build (no .NET install needed to run it) and
    zips it with Install.ps1 and the license as LilCalendar-<version>-<runtime>.zip. Returns the
    version, for example 1.0.12. The release workflow runs this; you can also run it locally to try
    a release download before publishing one.

.PARAMETER Runtime
    Runtimes to package. Defaults to both win-x64 and win-arm64.

.PARAMETER Output
    Folder for the zips. Defaults to artifacts\release. Its previous contents are deleted.

.PARAMETER Repository
    The GitHub repository (owner/name) the packaged app checks for updates. Defaults to the one in
    Directory.Build.props.

.EXAMPLE
    .\scripts\Package.ps1 -Runtime win-arm64
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string[]] $Runtime = @('win-x64', 'win-arm64'),
    [string] $Output,
    [string] $Repository
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src\LilCalendar\LilCalendar.csproj'
if (-not $Output) { $Output = Join-Path $repoRoot 'artifacts\release' }
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (Test-Path $Output) { Remove-Item -LiteralPath $Output -Recurse -Force }
New-Item -ItemType Directory -Path $Output | Out-Null

$properties = @('-p:PublishReadyToRun=true', '-p:DebugType=none')
if ($Repository) { $properties += "-p:LilCalendarRepository=$Repository" }

$version = $null
foreach ($rid in $Runtime) {
    $staging = Join-Path $repoRoot "artifacts\package\$rid"
    if (Test-Path $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }

    Write-Host "Publishing LilCalendar for $rid..."
    & dotnet publish $project --configuration Release --runtime $rid --self-contained true --output $staging --nologo @properties |
        Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.ps1') -Destination $staging
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $staging

    $info = (Get-Item -LiteralPath (Join-Path $staging 'LilCalendar.exe')).VersionInfo
    $built = "$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)"
    if ($version -and $version -ne $built) { throw "The $rid build is version $built, but an earlier build is $version." }
    $version = $built

    $zip = Join-Path $Output "LilCalendar-$version-$rid.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($staging, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
    Write-Host ("Created {0} ({1:N0} MB)" -f $zip, ((Get-Item -LiteralPath $zip).Length / 1MB))
}

$version

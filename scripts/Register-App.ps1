#Requires -Version 5.1
<#
.SYNOPSIS
    Registers LilCalendar with Microsoft Entra ID and connects the app to it.

.DESCRIPTION
    LilCalendar reads your calendar through Microsoft Graph, which requires an app registration
    (a client ID) in your organization's Microsoft Entra tenant. This script uses the Azure CLI to:

      1. Sign you in (if needed) and find your tenant.
      2. Create an app registration named "LilCalendar" that you own, or reuse it if it exists.
         It's a public client (no secret) with one delegated permission: Calendars.ReadBasic.
      3. Add the redirect URIs needed for Windows sign-in (WAM) and the browser fallback.
      4. Save the client ID and tenant to LilCalendar's settings.

    Your organization may not let everyone register apps or approve permissions. If a step is
    blocked, share README.md's "Connect to Microsoft 365" section with your IT admin.

    To connect to a registration that already exists, pass -ClientId (and -TenantId) to skip the
    Azure CLI steps and just save the settings.

.PARAMETER TenantId
    Tenant ID or domain to register in. Defaults to the tenant you're signed in to.

.PARAMETER DisplayName
    Name of the app registration. Defaults to LilCalendar.

.PARAMETER ClientId
    Use this existing application (client) ID instead of creating a registration.

.PARAMETER GrantAdminConsent
    Grant tenant-wide consent for Calendars.ReadBasic. Requires an administrator role.

.EXAMPLE
    .\scripts\Register-App.ps1

.EXAMPLE
    .\scripts\Register-App.ps1 -ClientId 11111111-2222-3333-4444-555555555555 -TenantId contoso.onmicrosoft.com
#>
[CmdletBinding()]
param(
    [string] $TenantId,
    [string] $DisplayName = 'LilCalendar',
    [string] $ClientId,
    [switch] $GrantAdminConsent
)

$ErrorActionPreference = 'Stop'
$graphAppId = '00000003-0000-0000-c000-000000000000'
$permission = 'Calendars.ReadBasic'

function Invoke-Az {
    # Runs az with the given arguments, returns its trimmed output, and throws if it fails.
    $output = & az @args
    if ($LASTEXITCODE -ne 0) { throw "Azure CLI command failed: az $($args -join ' ')" }
    return (($output | Out-String).Trim())
}

function Test-Az {
    # Runs az quietly and returns its trimmed output, or $null if it fails.
    $ErrorActionPreference = 'Continue'
    $output = & az @args 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    return (($output | Out-String).Trim())
}

function Invoke-AzWithRetry {
    # A new registration can take a few seconds to replicate, so retry before giving up.
    for ($attempt = 1; ; $attempt++) {
        $result = Test-Az @args
        if ($null -ne $result) { return $result }
        if ($attempt -ge 5) { return Invoke-Az @args }
        Write-Host 'Waiting for Microsoft Entra ID to catch up...'
        Start-Sleep -Seconds (5 * $attempt)
    }
}

function Get-SettingsPath {
    $dataDirectory = if ($env:LILCALENDAR_HOME) { $env:LILCALENDAR_HOME } else { Join-Path $env:LOCALAPPDATA 'LilCalendar' }
    return Join-Path $dataDirectory 'settings.json'
}

function Close-RunningApp {
    # A running copy saves its own settings when it closes, so close it before writing.
    $running = @(Get-Process -Name 'LilCalendar' -ErrorAction SilentlyContinue)
    foreach ($process in $running) {
        Write-Host "Closing LilCalendar (PID $($process.Id)) so it picks up the new settings..."
        [void] $process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) {
            throw 'LilCalendar is still running. Close it and run this script again.'
        }
    }
    return $running.Count -gt 0
}

function Save-ConnectionSettings {
    param([string] $NewClientId, [string] $NewTenantId)

    $path = Get-SettingsPath
    $settings = [ordered] @{}
    if (Test-Path $path) {
        $existing = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        foreach ($property in $existing.PSObject.Properties) { $settings[$property.Name] = $property.Value }
    }

    $changed = $settings['clientId'] -ne $NewClientId -or $settings['tenantId'] -ne $NewTenantId
    $settings['clientId'] = $NewClientId
    $settings['tenantId'] = $NewTenantId
    if ($changed) {
        # A different registration means a different sign-in, so forget the previous account.
        $settings.Remove('homeAccountId')
        $settings.Remove('signedOut')
    }

    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    $json = [pscustomobject] $settings | ConvertTo-Json
    [IO.File]::WriteAllText($path, $json, (New-Object Text.UTF8Encoding($false)))
    Write-Host "Saved connection settings to $path"
}

if ($ClientId) {
    $parsed = [guid]::Empty
    if (-not [guid]::TryParse($ClientId, [ref] $parsed)) { throw "'$ClientId' isn't a valid client ID (a GUID)." }
    if (-not $TenantId) { throw 'Pass -TenantId too. Single-tenant registrations need the tenant ID or domain.' }

    $null = Close-RunningApp
    Save-ConnectionSettings -NewClientId $parsed.ToString() -NewTenantId $TenantId
    Write-Host ''
    Write-Host 'Done. Start LilCalendar; choose "Sign in" if it asks.'
    return
}

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw 'This script needs the Azure CLI. Install it with "winget install Microsoft.AzureCLI", open a new terminal, and run this script again. Or register the app in the Microsoft Entra admin center (see README.md).'
}

# Sign in if needed. Many people can use Microsoft Entra without an Azure subscription.
$accountJson = Test-Az account show --only-show-errors
$currentTenant = if ($accountJson) { ($accountJson | ConvertFrom-Json).tenantId } else { $null }
if (-not $currentTenant -or ($TenantId -and $TenantId -ne $currentTenant)) {
    Write-Host 'Signing in to Microsoft Entra ID with the Azure CLI...'
    $loginArgs = @('login', '--allow-no-subscriptions', '--only-show-errors', '--output', 'none')
    if ($TenantId) { $loginArgs += @('--tenant', $TenantId) }
    Invoke-Az @loginArgs | Out-Null
}
$tenant = Invoke-Az account show --query tenantId --output tsv
Write-Host "Using tenant $tenant"

$scopeId = @((Invoke-Az ad sp show --id $graphAppId --query "oauth2PermissionScopes[?value=='$permission'].id" --output tsv) -split '\s+' | Where-Object { $_ })[0]
if (-not $scopeId) { throw "Couldn't find the Microsoft Graph $permission permission in this tenant." }

$appId = @((Invoke-Az ad app list --show-mine --query "[?displayName=='$DisplayName'].appId" --output tsv) -split '\s+' | Where-Object { $_ })[0]
if ($appId) {
    Write-Host "Reusing your existing app registration '$DisplayName' ($appId)"
} else {
    Write-Host "Creating app registration '$DisplayName'..."
    $appId = Invoke-Az ad app create --display-name $DisplayName --sign-in-audience AzureADMyOrg --query appId --output tsv
}

$manifest = Join-Path $env:TEMP "lilcalendar-permissions-$PID.json"
try {
    $access = @(@{
        resourceAppId  = $graphAppId
        resourceAccess = @(@{ id = $scopeId; type = 'Scope' })
    })
    [IO.File]::WriteAllText($manifest, (ConvertTo-Json -InputObject $access -Depth 5), (New-Object Text.UTF8Encoding($false)))

    Invoke-AzWithRetry ad app update --id $appId `
        --is-fallback-public-client true `
        --public-client-redirect-uris "ms-appx-web://microsoft.aad.brokerplugin/$appId" 'http://localhost' `
        --required-resource-accesses "@$manifest" | Out-Null
} finally {
    Remove-Item -LiteralPath $manifest -ErrorAction SilentlyContinue
}
Write-Host "Configured $permission, public client flows, and redirect URIs"

if (-not (Test-Az ad sp show --id $appId --query id --output tsv)) {
    Invoke-AzWithRetry ad sp create --id $appId --query id --output tsv | Out-Null
}

if ($GrantAdminConsent) {
    Write-Host 'Granting tenant-wide consent...'
    try {
        Invoke-AzWithRetry ad app permission admin-consent --id $appId | Out-Null
    } catch {
        throw 'Granting consent failed. It needs an administrator role such as Cloud Application Administrator.'
    }
}

$null = Close-RunningApp
Save-ConnectionSettings -NewClientId $appId -NewTenantId $tenant

Write-Host ''
Write-Host "Done. Client ID: $appId"
Write-Host 'Start LilCalendar; choose "Sign in" if it asks. The first time, Windows may ask you to approve'
Write-Host 'reading your calendar. If it says an administrator must approve, see README.md.'

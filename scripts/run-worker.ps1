#Requires -Version 7.0
<#
.SYNOPSIS
    Runs the scanner Worker on THIS computer (Docker Desktop), connected to the hosted Render database.
    Render has no free background worker; scans run only while this window is open.

.DESCRIPTION
    1. Render → solvosky-easm-db → Access Control: add this computer's public IP (<ip>/32).
    2. Run this script and paste the database's "External Database URL" when asked (hidden, never saved).
    3. Leave the window open while scans should run; Ctrl+C stops the Worker. Remove the IP again when done.

    The connection is encrypted (SSL Mode=Require). Scans leave from this computer's internet connection – scan only
    identifiers whose owners agreed to it.

    By default only requested scans run (Scan now, first scans of new identifiers): daily Auto scans and IP location
    lookups are off. Switch them on with -AutoScans / -GeoLocation (on the VPS later they are on by default).

.EXAMPLE
    pwsh ./scripts/run-worker.ps1
    pwsh ./scripts/run-worker.ps1 -Rebuild     # after pulling new code
    pwsh ./scripts/run-worker.ps1 -AutoScans -GeoLocation
#>
[CmdletBinding()]
param(
    # Build the Worker image again (after git pull).
    [switch] $Rebuild,
    # Also queue daily Auto scans (off by default: only Scan now and first scans run).
    [switch] $AutoScans,
    # Also look up IP locations (threat map, IP Tracking location column). Off by default.
    [switch] $GeoLocation
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$image = 'solvosky-easm-worker'

docker version --format '{{.Server.Version}}' *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop is not running. Start it and try again.' }

docker image inspect $image *> $null
$haveImage = ($LASTEXITCODE -eq 0)
if ($Rebuild -or -not $haveImage) {
    Write-Host 'Building the Worker image (a few minutes the first time)...'
    docker build -f (Join-Path $root 'backend/Dockerfile.worker') -t $image (Join-Path $root 'backend')
    if ($LASTEXITCODE -ne 0) { throw 'Docker build failed – see the error above.' }
}

$secure = Read-Host 'External Database URL (postgresql://...)' -AsSecureString
$url = [System.Net.NetworkCredential]::new('', $secure).Password
Remove-Variable secure
if ($url -notmatch '^postgres(ql)?://(?<user>[^:@/]+):(?<pass>[^@]+)@(?<host>[^:/]+)(:(?<port>\d+))?/(?<db>[^?]+)') {
    throw 'That does not look like a PostgreSQL URL (postgresql://user:password@host/database).'
}
$port = if ($Matches.port) { $Matches.port } else { '5432' }

# Passed through the environment (not on the command line), so the password is not shown in the process list.
$env:ConnectionStrings__Postgres = "Host=$($Matches.host);Port=$port;Database=$($Matches.db);" +
    "Username=$([uri]::UnescapeDataString($Matches.user));Password=$([uri]::UnescapeDataString($Matches.pass));" +
    'SSL Mode=Require;Timeout=30;Command Timeout=300'
Remove-Variable url

try {
    Write-Host 'Worker running – scans are processed while this window is open. Ctrl+C to stop.' -ForegroundColor Green
    docker run --rm --name solvosky-easm-worker `
        -e ConnectionStrings__Postgres `
        -e Scanning__MaxParallelScans=1 `
        -e "Scanning__AutoScans=$($AutoScans.IsPresent)" `
        -e "Scanning__GeoLocation=$($GeoLocation.IsPresent)" `
        $image
}
finally {
    Remove-Item Env:ConnectionStrings__Postgres -ErrorAction SilentlyContinue
}

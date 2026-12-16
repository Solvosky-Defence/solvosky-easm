#Requires -Version 7.0
<#
.SYNOPSIS
    Runs database work against a HOSTED database (Render test environment) from this computer:
    applies the EF Core migrations and, optionally, creates the first Super Admin.

.DESCRIPTION
    Paste the database's "External Database URL" from the Render dashboard when asked (it is read without being shown
    and never written to disk). Before running, add this computer's public IP to the database's "Access Control" list
    in Render, and remove it again afterwards. The connection is always encrypted (SSL Mode=Require).

.EXAMPLE
    pwsh ./scripts/db-remote.ps1
    pwsh ./scripts/db-remote.ps1 -CreateSuperAdmin -Email admin@solvosky.in -Name "Uttam Kumar"
    pwsh ./scripts/db-remote.ps1 -CreateSuperAdmin -Additional -Email backup@solvosky.in -Name "Backup Admin"
#>
[CmdletBinding()]
param(
    [switch] $CreateSuperAdmin,
    [string] $Email,
    [string] $Name,
    # A Super Admin already exists and another one is wanted on purpose (e.g. a backup account).
    [switch] $Additional
)
$ErrorActionPreference = 'Stop'

if ($CreateSuperAdmin -and (-not $Email -or -not $Name)) {
    throw 'Use -Email and -Name with -CreateSuperAdmin.'
}

$secure = Read-Host 'External Database URL (postgresql://...)' -AsSecureString
$url = [System.Net.NetworkCredential]::new('', $secure).Password
Remove-Variable secure

# postgresql://user:password@host[:port]/database  ->  Npgsql key=value form
if ($url -notmatch '^postgres(ql)?://(?<user>[^:@/]+):(?<pass>[^@]+)@(?<host>[^:/]+)(:(?<port>\d+))?/(?<db>[^?]+)') {
    throw 'That does not look like a PostgreSQL URL (postgresql://user:password@host/database).'
}
# Keep every part now: a later -match would replace $Matches.
$port = if ($Matches.port) { $Matches.port } else { '5432' }
$dbHost = $Matches.host
$dbName = $Matches.db
$dbUser = [uri]::UnescapeDataString($Matches.user)
$dbPassword = [uri]::UnescapeDataString($Matches.pass)

# The host name is not secret: show it so a wrong copy is easy to spot.
Write-Host "Database server: $dbHost (port $port)"
if ($dbHost -notmatch '\.') {
    throw "'$dbHost' is Render's INTERNAL host name, which only works inside Render. Copy the EXTERNAL Database URL instead (its host ends with '.render.com')."
}
try {
    [System.Net.Dns]::GetHostAddresses($dbHost) | Out-Null
}
catch {
    throw "This computer cannot find '$dbHost'. Check the URL was copied completely, and that no VPN or firewall blocks DNS."
}
$connection = "Host=$dbHost;Port=$port;Database=$dbName;Username=$dbUser;Password=$dbPassword;" +
    'SSL Mode=Require;Timeout=30;Command Timeout=300'
Remove-Variable url, dbPassword

$root = Split-Path -Parent $PSScriptRoot
Push-Location (Join-Path $root 'backend')
try {
    dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    Write-Host 'Applying migrations...'
    dotnet ef database update `
        --project src/SolvoSky.Easm.Infrastructure `
        --startup-project src/SolvoSky.Easm.Api `
        --connection $connection
    if ($LASTEXITCODE -ne 0) { throw 'Migration failed – see the error above.' }
    Write-Host 'Database is up to date.' -ForegroundColor Green

    if ($CreateSuperAdmin) {
        # Only for this command: the API process uses the hosted database instead of the local one.
        $env:ConnectionStrings__Postgres = $connection
        try {
            $cliArgs = @('create-super-admin', '--email', $Email, '--name', $Name)
            if ($Additional) { $cliArgs += '--additional' }
            dotnet run --project src/SolvoSky.Easm.Api -- @cliArgs
            if ($LASTEXITCODE -ne 0) { throw 'Creating the Super Admin failed – see the error above.' }
        }
        finally {
            Remove-Item Env:ConnectionStrings__Postgres -ErrorAction SilentlyContinue
        }
    }
}
finally {
    Remove-Variable connection -ErrorAction SilentlyContinue
    Pop-Location
}

#Requires -Version 7.0
<#
.SYNOPSIS
    Applies all EF Core migrations to the LOCAL database as easm_owner.
    The password is read from infrastructure/.env and never printed.

.EXAMPLE
    pwsh ./scripts/db-update.ps1
#>
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $root 'infrastructure/.env'

if (-not (Test-Path $envFile)) {
    throw "infrastructure/.env not found. Run ./scripts/setup-local-env.ps1 first."
}

$settings = @{}
foreach ($line in Get-Content $envFile) {
    if ($line -match '^([A-Z_]+)=(.*)$') {
        $settings[$Matches[1]] = $Matches[2]
    }
}

# Migrations run as the schema owner – never as the application user (docs/foundation/12).
$ownerConnection = "Host=localhost;Port=$($settings.POSTGRES_PORT);Database=$($settings.POSTGRES_DB);Username=easm_owner;Password=$($settings.EASM_OWNER_PASSWORD)"

Push-Location (Join-Path $root 'backend')
try {
    dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    dotnet ef database update `
        --project src/SolvoSky.Easm.Infrastructure `
        --startup-project src/SolvoSky.Easm.Api `
        --connection $ownerConnection
    if ($LASTEXITCODE -ne 0) { throw 'Migration failed – see the error above.' }

    Write-Host 'Database is up to date.' -ForegroundColor Green
}
finally {
    Pop-Location
}

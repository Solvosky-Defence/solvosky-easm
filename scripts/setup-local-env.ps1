#Requires -Version 7.0
<#
.SYNOPSIS
    Creates infrastructure/.env with strong random passwords and stores the matching connection strings
    in dotnet user-secrets for the API and the Worker. Passwords are never printed.

.DESCRIPTION
    Run once on a new machine, or with -Force to replace all local passwords.
    After running it, reset the local database so the new passwords are used:
        cd infrastructure; docker compose down -v; docker compose up -d

.EXAMPLE
    pwsh ./scripts/setup-local-env.ps1
    pwsh ./scripts/setup-local-env.ps1 -Force
#>
[CmdletBinding()]
param(
    # Replace an existing infrastructure/.env (a backup .env.bak is kept).
    [switch] $Force
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $root 'infrastructure/.env'
$exampleFile = Join-Path $root 'infrastructure/.env.example'

if ((Test-Path $envFile) -and -not $Force) {
    throw "infrastructure/.env already exists. Run again with -Force to replace it (a backup is kept)."
}

function New-Secret {
    # 24 random bytes as hex: letters and digits only, safe in connection strings.
    [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
}

$secrets = @{
    POSTGRES_PASSWORD   = New-Secret
    EASM_OWNER_PASSWORD = New-Secret
    EASM_APP_PASSWORD   = New-Secret
    REDIS_PASSWORD      = New-Secret
    PGADMIN_PASSWORD    = New-Secret
}

$lines = Get-Content $exampleFile | ForEach-Object {
    if ($_ -match '^([A-Z_]+)=change-me$' -and $secrets.ContainsKey($Matches[1])) {
        "$($Matches[1])=$($secrets[$Matches[1]])"
    }
    else {
        $_
    }
}

if (Test-Path $envFile) {
    Copy-Item $envFile "$envFile.bak" -Force
}

Set-Content -Path $envFile -Value $lines -Encoding utf8

$settings = @{}
foreach ($line in $lines) {
    if ($line -match '^([A-Z_]+)=(.*)$') {
        $settings[$Matches[1]] = $Matches[2]
    }
}

# Runtime connection: least-privilege role easm_app (data access only).
$postgres = "Host=localhost;Port=$($settings.POSTGRES_PORT);Database=$($settings.POSTGRES_DB);Username=easm_app;Password=$($settings.EASM_APP_PASSWORD)"
$redis = "localhost:$($settings.REDIS_PORT),password=$($settings.REDIS_PASSWORD)"

foreach ($project in 'SolvoSky.Easm.Api', 'SolvoSky.Easm.Worker') {
    $projectFile = Join-Path $root "backend/src/$project/$project.csproj"

    dotnet user-secrets set 'ConnectionStrings:Postgres' $postgres --project $projectFile | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets failed for $project (Postgres)." }

    dotnet user-secrets set 'ConnectionStrings:Redis' $redis --project $projectFile | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets failed for $project (Redis)." }
}

Write-Host ''
Write-Host 'Done:' -ForegroundColor Green
Write-Host '  - infrastructure/.env created with new random passwords (not printed, not committed)'
Write-Host '  - user-secrets set for SolvoSky.Easm.Api and SolvoSky.Easm.Worker (user easm_app)'
Write-Host ''
Write-Host 'Next: reset the local database so it uses the new passwords:' -ForegroundColor Yellow
Write-Host '  cd infrastructure'
Write-Host '  docker compose down -v'
Write-Host '  docker compose up -d'

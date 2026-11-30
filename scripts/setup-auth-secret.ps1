#Requires -Version 7.0
<#
.SYNOPSIS
    Creates the JWT signing key for local development and stores it in dotnet user-secrets (never in files in git).

.DESCRIPTION
    Auth:SigningKey = 64 random bytes, base64 (HMAC-SHA256, decision S2). The key is never printed.
    Turnstile uses Cloudflare's public test secret in Development (appsettings.Development.json), so no
    Cloudflare account is needed locally. Production keys come from the secret store (Phase K).

    Changing the key signs everyone out (existing access tokens become invalid).

.EXAMPLE
    pwsh ./scripts/setup-auth-secret.ps1
    pwsh ./scripts/setup-auth-secret.ps1 -Force
#>
[CmdletBinding()]
param(
    # Replace an existing key.
    [switch] $Force
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'backend/src/SolvoSky.Easm.Api/SolvoSky.Easm.Api.csproj'

$existing = dotnet user-secrets list --project $project 2>$null | Select-String -Pattern '^Auth:SigningKey\s*='
if ($existing -and -not $Force) {
    Write-Host 'Auth:SigningKey already exists in user-secrets. Use -Force to replace it.' -ForegroundColor Yellow
    return
}

$key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
dotnet user-secrets set 'Auth:SigningKey' $key --project $project | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets failed for Auth:SigningKey.' }

Remove-Variable key
Write-Host 'Auth:SigningKey stored in user-secrets for SolvoSky.Easm.Api.' -ForegroundColor Green

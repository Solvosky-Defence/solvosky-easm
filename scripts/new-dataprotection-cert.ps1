#Requires -Version 7.0
<#
.SYNOPSIS
    Creates the certificate that encrypts the Data Protection keys (authenticator secrets, sign-in step tokens) at rest.

.DESCRIPTION
    Creates a self-signed RSA 3072 certificate with a random password and writes, OUTSIDE the repository:
      dataprotection-<date>.pfx         the certificate with its private key (keep it as the backup)
      dataprotection-<date>.render.txt  the two values for the server (base64 of the PFX and the password)

    On the server (Render -> solvosky-easm-api -> Environment) set:
      DataProtection__KeyCertificate          = the base64 value
      DataProtection__KeyCertificatePassword  = the password

    IMPORTANT: store the .pfx and its password in the password manager. If the certificate is lost, the keys it
    encrypted can no longer be read: every user would have to set up the authenticator again.
    Delete the .render.txt file after copying the values. Never put either file into git, chat or e-mail.

    -UserSecrets also stores the values in dotnet user-secrets of the API and the Worker (local development only;
    use a different certificate locally than on the server).

.EXAMPLE
    pwsh ./scripts/new-dataprotection-cert.ps1
    pwsh ./scripts/new-dataprotection-cert.ps1 -OutputFolder D:\Secrets\SolvoSky
    pwsh ./scripts/new-dataprotection-cert.ps1 -UserSecrets
#>
[CmdletBinding()]
param(
    # Folder for the two files. Must be outside the repository.
    [string] $OutputFolder = (Join-Path ([Environment]::GetFolderPath('UserProfile')) 'SolvoSky-secrets'),

    # Also store the values in dotnet user-secrets (local development).
    [switch] $UserSecrets
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Split-Path -Parent $PSScriptRoot)).Path
$folder = [IO.Path]::GetFullPath($OutputFolder)
$inside = $folder.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or
    $folder.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)
if ($inside) {
    throw "Choose an output folder outside the repository ($root): the certificate must never be committed."
}
New-Item -ItemType Directory -Force -Path $folder | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$pfxPath = Join-Path $folder "dataprotection-$stamp.pfx"
$txtPath = Join-Path $folder "dataprotection-$stamp.render.txt"

# Random password: 32 bytes, base64url.
$password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_')

$rsa = [Security.Cryptography.RSA]::Create(3072)
try {
    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new(
        'CN=SolvoSky EASM Data Protection',
        $rsa,
        [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $now = [DateTimeOffset]::UtcNow
    $certificate = $request.CreateSelfSigned($now.AddDays(-1), $now.AddYears(10))
    try {
        $pfx = $certificate.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $password)
    }
    finally {
        $certificate.Dispose()
    }
}
finally {
    $rsa.Dispose()
}

$base64 = [Convert]::ToBase64String($pfx)
[IO.File]::WriteAllBytes($pfxPath, $pfx)
Set-Content -Path $txtPath -Encoding utf8NoBOM -Value @(
    '# Copy into Render (solvosky-easm-api -> Environment), then DELETE this file.'
    "DataProtection__KeyCertificate=$base64"
    "DataProtection__KeyCertificatePassword=$password"
)

if ($UserSecrets) {
    foreach ($project in 'backend/src/SolvoSky.Easm.Api/SolvoSky.Easm.Api.csproj', 'backend/src/SolvoSky.Easm.Worker/SolvoSky.Easm.Worker.csproj') {
        $path = Join-Path $root $project
        dotnet user-secrets set 'DataProtection:KeyCertificate' $base64 --project $path | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets failed for $project." }
        dotnet user-secrets set 'DataProtection:KeyCertificatePassword' $password --project $path | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets failed for $project." }
    }
    Write-Host 'Stored in user-secrets of the API and the Worker (local development).' -ForegroundColor Green
}

Remove-Variable password, base64, pfx

Write-Host "Certificate:      $pfxPath" -ForegroundColor Green
Write-Host "Values to copy:   $txtPath" -ForegroundColor Green
Write-Host 'Next: put the .pfx and its password into the password manager, copy the two values into Render,' -ForegroundColor Yellow
Write-Host '      then delete the .render.txt file.' -ForegroundColor Yellow

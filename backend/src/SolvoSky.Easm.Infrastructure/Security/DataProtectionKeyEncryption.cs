using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Security;

/// <summary>
/// Encryption of the Data Protection key ring at rest (SEC-DATA-04). The keys protect the authenticator (TOTP) secrets
/// and the sign-in step tokens and are stored in the database, so without encryption a copy of the database would be
/// enough to decrypt every authenticator secret. The certificate (RSA, PFX, base64) and its password come from the
/// secret store only: dotnet user-secrets locally, the server's environment variables (Render dashboard) in
/// production – never from files in git. Create one with scripts/new-dataprotection-cert.ps1.
/// </summary>
internal static class DataProtectionKeyEncryption
{
    public const string SectionName = "DataProtection";

    /// <summary>Base64 of the PFX file (certificate with its private key).</summary>
    public const string CertificateSetting = SectionName + ":KeyCertificate";

    /// <summary>Password of the PFX file.</summary>
    public const string PasswordSetting = SectionName + ":KeyCertificatePassword";

    public const int MinimumRsaKeyBits = 2048;

    /// <summary>
    /// Reads the certificate. Returns <c>null</c> when none is configured. A configured but unusable certificate stops
    /// the start-up with a clear message (never the password): silently running with unencrypted keys would be worse.
    /// </summary>
    public static X509Certificate2? LoadCertificate(string? base64Pfx, string? password)
    {
        if (string.IsNullOrWhiteSpace(base64Pfx))
        {
            return null;
        }

        byte[] pfx;
        try
        {
            pfx = Convert.FromBase64String(base64Pfx.Trim());
        }
        catch (FormatException)
        {
            throw Invalid("the value is not base64");
        }

        X509Certificate2 certificate;
        try
        {
            // Ephemeral: the private key stays in memory and is never written to the machine's key store
            // (not supported on macOS, where the default is used).
            var flags = OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet;
            certificate = X509CertificateLoader.LoadPkcs12(pfx, password, flags);
        }
        catch (CryptographicException)
        {
            throw Invalid("the PFX cannot be opened (wrong password or not a PFX file)");
        }

        using var publicKey = certificate.GetRSAPublicKey();
        if (!certificate.HasPrivateKey || publicKey is null || publicKey.KeySize < MinimumRsaKeyBits)
        {
            certificate.Dispose();
            throw Invalid($"it must be an RSA certificate of at least {MinimumRsaKeyBits} bits, including its private key");
        }

        return certificate;
    }

    /// <summary>
    /// True when the stored key XML holds its secret in readable form, i.e. it was written before the key ring was
    /// encrypted (or without a certificate). Encrypted keys contain an <c>encryptedSecret</c> element instead.
    /// </summary>
    public static bool IsStoredUnencrypted(string? keyXml) =>
        !string.IsNullOrEmpty(keyXml) && !keyXml.Contains("<encryptedSecret", StringComparison.Ordinal);

    private static InvalidOperationException Invalid(string reason) =>
        new($"{CertificateSetting} is set but cannot be used: {reason}. Fix or remove the setting (see docs/deployment-render.md).");
}

/// <summary>Whether the key ring is encrypted with a certificate in this process.</summary>
internal sealed record DataProtectionKeyEncryptionState(bool Enabled);

/// <summary>
/// Start-up check. Without a certificate outside Development/Testing it logs a warning on every start. With a
/// certificate, if the current key was stored unencrypted (created before the certificate was added), it creates a new
/// key – encrypted – that is used from now on. Older keys stay readable, so nothing signed or encrypted earlier breaks;
/// authenticator secrets move to the new key at the owner's next sign-in (<see cref="DataProtectionMfaSecretProtector"/>).
/// A failure here is logged and never stops the application.
/// </summary>
internal sealed partial class DataProtectionKeyEncryptionCheck(
    DataProtectionKeyEncryptionState state,
    IKeyManager keyManager,
    IServiceScopeFactory scopes,
    TimeProvider time,
    IHostEnvironment environment,
    ILogger<DataProtectionKeyEncryptionCheck> logger) : IHostedService
{
    /// <summary>Same lifetime as keys the framework creates by itself.</summary>
    public static readonly TimeSpan NewKeyLifetime = TimeSpan.FromDays(90);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!state.Enabled)
        {
            if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            {
                LogNotEncrypted(logger, DataProtectionKeyEncryption.CertificateSetting);
            }

            return;
        }

        try
        {
            var now = time.GetUtcNow();
            var current = keyManager.GetAllKeys()
                .Where(k => !k.IsRevoked && k.ActivationDate <= now && k.ExpirationDate > now)
                .OrderByDescending(k => k.ActivationDate)
                .FirstOrDefault();
            if (current is null)
            {
                return; // the first use creates a new key, already encrypted
            }

            var friendlyName = $"key-{current.KeyId:D}";
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<EasmDbContext>();
            var xml = await db.DataProtectionKeys.AsNoTracking()
                .Where(k => k.FriendlyName == friendlyName)
                .Select(k => k.Xml)
                .FirstOrDefaultAsync(cancellationToken);

            if (!DataProtectionKeyEncryption.IsStoredUnencrypted(xml))
            {
                return;
            }

            var created = keyManager.CreateNewKey(now, now.Add(NewKeyLifetime));
            LogNewEncryptedKey(logger, current.KeyId, created.KeyId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCheckFailed(logger, ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Data Protection keys are stored WITHOUT encryption: set {Setting} and its password in the secret store (SEC-DATA-04)")]
    private static partial void LogNotEncrypted(ILogger logger, string setting);

    [LoggerMessage(Level = LogLevel.Information, Message = "Data Protection key {OldKeyId} was stored unencrypted; new encrypted key {NewKeyId} is used from now on")]
    private static partial void LogNewEncryptedKey(ILogger logger, Guid oldKeyId, Guid newKeyId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Data Protection key encryption check failed; the application continues with the existing keys")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Infrastructure.Security;

namespace SolvoSky.Easm.UnitTests.Security;

public sealed class DataProtectionKeyEncryptionTests
{
    private const string Password = "test-only-pfx-password";

    [Fact]
    public void NoCertificateConfigured_KeysStayAsBefore()
    {
        DataProtectionKeyEncryption.LoadCertificate(null, null).ShouldBeNull();
        DataProtectionKeyEncryption.LoadCertificate("   ", Password).ShouldBeNull();
    }

    [Fact]
    public void ValidPfx_IsLoadedWithItsPrivateKey()
    {
        using var certificate = DataProtectionKeyEncryption.LoadCertificate(Base64(RsaPfx(2048)), Password);

        certificate.ShouldNotBeNull();
        certificate!.HasPrivateKey.ShouldBeTrue();
    }

    [Fact]
    public void WrongPassword_StopsTheStart_WithoutRevealingThePassword()
    {
        var error = Should.Throw<InvalidOperationException>(() =>
            DataProtectionKeyEncryption.LoadCertificate(Base64(RsaPfx(2048)), "wrong-password-123"));

        error.Message.ShouldContain(DataProtectionKeyEncryption.CertificateSetting);
        error.Message.ShouldNotContain("wrong-password-123");
    }

    [Fact]
    public void NotBase64_StopsTheStart()
    {
        Should.Throw<InvalidOperationException>(() => DataProtectionKeyEncryption.LoadCertificate("not base64 !", Password));
    }

    [Fact]
    public void WeakKey_NonRsaKey_OrMissingPrivateKey_AreRefused()
    {
        Should.Throw<InvalidOperationException>(() => DataProtectionKeyEncryption.LoadCertificate(Base64(RsaPfx(1024)), Password));
        Should.Throw<InvalidOperationException>(() => DataProtectionKeyEncryption.LoadCertificate(Base64(EcdsaPfx()), Password));
        Should.Throw<InvalidOperationException>(() => DataProtectionKeyEncryption.LoadCertificate(Base64(PublicOnlyPfx()), Password));
    }

    [Theory]
    [InlineData("<key id=\"1\"><descriptor><masterKey><value>c2VjcmV0</value></masterKey></descriptor></key>", true)]
    [InlineData("<key id=\"1\"><descriptor><encryptedSecret decryptorType=\"x\"><EncryptedData /></encryptedSecret></descriptor></key>", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void StoredKeyXml_TellsWhetherItIsEncrypted(string? xml, bool unencrypted)
    {
        DataProtectionKeyEncryption.IsStoredUnencrypted(xml).ShouldBe(unencrypted);
    }

    [Fact]
    public void KeyRing_IsStoredEncrypted_AndCannotBeReadWithoutTheCertificate()
    {
        var keys = Directory.CreateTempSubdirectory("easm-dp-");
        try
        {
            using var certificate = DataProtectionKeyEncryption.LoadCertificate(Base64(RsaPfx(2048)), Password)!;
            var payload = Provider(keys, certificate).CreateProtector("test").Protect("authenticator secret");

            var stored = string.Concat(keys.GetFiles("*.xml").Select(f => File.ReadAllText(f.FullName)));
            stored.ShouldContain("<encryptedSecret");
            DataProtectionKeyEncryption.IsStoredUnencrypted(stored).ShouldBeFalse();

            // Another process with the same certificate (API restart, Worker) reads it …
            Provider(keys, certificate).CreateProtector("test").Unprotect(payload).ShouldBe("authenticator secret");

            // … a copy of the keys without the certificate does not.
            Should.Throw<CryptographicException>(() => Provider(keys, null).CreateProtector("test").Unprotect(payload));
        }
        finally
        {
            DeleteQuietly(keys);
        }
    }

    [Fact]
    public void MfaSecret_FromAnOlderKey_IsReported_SoItCanBeEncryptedAgain()
    {
        var keys = Directory.CreateTempSubdirectory("easm-dp-");
        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection().SetApplicationName("SolvoSky.Easm.Tests").PersistKeysToFileSystem(keys);
            using var provider = services.BuildServiceProvider();
            var protector = new DataProtectionMfaSecretProtector(provider.GetRequiredService<IDataProtectionProvider>());
            var secret = Totp.NewSecret();

            var original = protector.Protect(secret);
            protector.Unprotect(original, out var olderKey).ShouldBe(secret);
            olderKey.ShouldBeFalse();

            // A new key becomes the current one (as after adding the certificate).
            var now = DateTimeOffset.UtcNow;
            provider.GetRequiredService<IKeyManager>().CreateNewKey(now, now.AddDays(90));

            // The key ring is refreshed in the background (.NET 9 and later): the first reads after a new key may still
            // use the cached ring. Wait (at most 10 s) until the new key is the current one – the old secret must stay
            // readable on every read.
            var deadline = DateTime.UtcNow.AddSeconds(10);
            do
            {
                protector.Unprotect(original, out olderKey).ShouldBe(secret);
                if (olderKey)
                {
                    break;
                }

                Thread.Sleep(50);
            }
            while (DateTime.UtcNow < deadline);

            olderKey.ShouldBeTrue();

            var again = protector.Protect(secret);
            protector.Unprotect(again, out olderKey).ShouldBe(secret);
            olderKey.ShouldBeFalse();
        }
        finally
        {
            DeleteQuietly(keys);
        }
    }

    /// <summary>
    /// Removes the temporary key folder. On Windows a virus scanner may still hold a just-written key file; the folder
    /// is then left in the temp directory rather than failing a test whose checks all passed.
    /// </summary>
    private static void DeleteQuietly(DirectoryInfo folder)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                folder.Refresh();
                if (folder.Exists)
                {
                    folder.Delete(recursive: true);
                }

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static IDataProtectionProvider Provider(DirectoryInfo keys, X509Certificate2? certificate)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddDataProtection().SetApplicationName("SolvoSky.Easm.Tests").PersistKeysToFileSystem(keys);
        if (certificate is not null)
        {
            builder.ProtectKeysWithCertificate(certificate);
        }

        return services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>();
    }

    private static string Base64(byte[] pfx) => Convert.ToBase64String(pfx);

    private static byte[] RsaPfx(int bits)
    {
        using var rsa = RSA.Create(bits);
        var request = new CertificateRequest("CN=SolvoSky EASM test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.Export(X509ContentType.Pfx, Password);
    }

    private static byte[] EcdsaPfx()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=SolvoSky EASM test", ecdsa, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.Export(X509ContentType.Pfx, Password);
    }

    private static byte[] PublicOnlyPfx()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=SolvoSky EASM test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var full = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        using var publicOnly = X509CertificateLoader.LoadCertificate(full.RawData);
        return publicOnly.Export(X509ContentType.Pfx, Password);
    }
}
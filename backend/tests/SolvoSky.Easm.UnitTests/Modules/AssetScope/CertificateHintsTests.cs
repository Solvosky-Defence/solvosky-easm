using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

namespace SolvoSky.Easm.UnitTests.Modules.AssetScope;

/// <summary>"Issued by" from Certificate Transparency: issuer organisation per name, wildcard fallback, newest wins.</summary>
public sealed class CertificateHintsTests
{
    [Theory]
    [InlineData("C=US, O=Let's Encrypt, CN=R11", "Let's Encrypt")]
    [InlineData("C=US, O=\"DigiCert, Inc.\", CN=DigiCert Global G2 TLS RSA SHA256 2020 CA1", "DigiCert, Inc.")]
    [InlineData("CN=Example Internal CA", "Example Internal CA")]
    [InlineData("", null)]
    public void Organization_IsReadFromTheIssuerName(string dn, string? expected) =>
        CertificateHints.Organization(dn).ShouldBe(expected);

    [Fact]
    public void Hosts_GetTheirOwnOrTheWildcardIssuer_NewestCertificateWins()
    {
        var hints = new Dictionary<string, CertificateHint>(StringComparer.Ordinal);
        var old = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var recent = old.AddYears(1);

        CertificateHints.Add(hints, "shop.example.com", "C=US, O=Old CA, CN=X", old, "example.com", 100);
        CertificateHints.Add(hints, "shop.example.com", "C=US, O=Let's Encrypt, CN=R11", recent, "example.com", 100);
        CertificateHints.Add(hints, "*.example.com\nexample.com", "C=US, O=DigiCert Inc, CN=Y", recent, "example.com", 100);
        CertificateHints.Add(hints, "evil.attacker.net", "C=US, O=Evil CA, CN=Z", recent, "example.com", 100);

        CertificateHints.For(hints, "shop.example.com")!.Issuer.ShouldBe("Let's Encrypt");
        CertificateHints.For(hints, "vpn.example.com")!.Issuer.ShouldBe("DigiCert Inc"); // covered by *.example.com
        CertificateHints.For(hints, "a.b.other.com").ShouldBeNull();
        hints.Keys.ShouldNotContain("evil.attacker.net"); // names outside the verified domain are ignored
    }
}

using System.Security.Cryptography;
using System.Text;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>Finding keys, evidence and change-history snapshots (shared core for every module).</summary>
public sealed class FindingHistoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 6, 30, 0, TimeSpan.Zero);

    private static Asset Host(string name = "www.example.com")
    {
        var asset = Asset.Discover(Guid.NewGuid(), AssetKind.Subdomain, name, "example.com", null, baseline: true, Now);
        asset.ObserveResolved(["crtsh"], ["203.0.113.10"], [], false, false, false, Now);
        return asset;
    }

    [Fact]
    public void Fingerprint_WithoutKey_IsUnchanged_SoExistingFindingsKeepMatching()
    {
        var asset = Host();
        var original = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("assetscope|subdomain-mapper|subdomain|Subdomain|www.example.com")));

        FindingWriter.Fingerprint("assetscope", "subdomain-mapper", "subdomain", asset).ShouldBe(original);
        FindingWriter.Fingerprint("assetscope", "subdomain-mapper", "subdomain", asset, key: null).ShouldBe(original);
        FindingWriter.Fingerprint("assetscope", "subdomain-mapper", "subdomain", asset, key: "  ").ShouldBe(original);
    }

    [Fact]
    public void Fingerprint_OfMovedSubModules_KeepsTheFormerModule_SoRescansMatchExistingFindings()
    {
        var asset = Host();

        // Tech Stack and Historic IP moved from InfraSight to Asset Radar, Admin Portal from VulnIntel to Surface Intelligence.
        FindingWriter.Fingerprint("assetscope", "tech-stack", "technology", asset, "nginx")
            .ShouldBe(FindingWriter.Fingerprint("infrasight", "tech-stack", "technology", asset, "nginx"));
        FindingWriter.Fingerprint("assetscope", "historic-ip", "ip", asset)
            .ShouldBe(FindingWriter.Fingerprint("infrasight", "historic-ip", "ip", asset));
        FindingWriter.Fingerprint("surfacewatch", "admin-portal", "portal", asset, "/admin")
            .ShouldBe(FindingWriter.Fingerprint("vulnintel", "admin-portal", "portal", asset, "/admin"));

        var original = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("infrasight|historic-ip|ip|Subdomain|www.example.com")));
        FindingWriter.Fingerprint("assetscope", "historic-ip", "ip", asset).ShouldBe(original);
    }

    [Fact]
    public void Fingerprint_WithKeys_SeparatesFindingsOnOneAsset()
    {
        var asset = Host();
        var rdp = FindingWriter.Fingerprint("surfacewatch", "open-ports", "port", asset, "tcp/3389");
        var ssh = FindingWriter.Fingerprint("surfacewatch", "open-ports", "port", asset, "tcp/22");

        rdp.ShouldNotBe(ssh);
        FindingWriter.Fingerprint("surfacewatch", "open-ports", "port", asset, " TCP/3389 ").ShouldBe(rdp); // normalised
    }

    [Fact]
    public void Keys_AreValidated()
    {
        Finding.NormalizeKey(" CVE-2024-1234 ").ShouldBe("cve-2024-1234");
        Finding.NormalizeKey(null).ShouldBe(string.Empty);
        Should.Throw<ArgumentException>(() => Finding.NormalizeKey(new string('x', Finding.KeyMaxLength + 1)));
        Should.Throw<ArgumentException>(() => Finding.NormalizeKey("tcp/\n22")); // a control character inside the key (ends are trimmed)
    }

    [Fact]
    public void Evidence_IsLimited()
    {
        var finding = Finding.Open(Guid.NewGuid(), "SW-OP-2612-0001", "surfacewatch", "open-ports", "port", Guid.NewGuid(),
            new string('a', Finding.FingerprintLength), "203.0.113.5", null, FindingSeverity.High, Now, "tcp/3389");

        finding.Key.ShouldBe("tcp/3389");
        finding.SetEvidence("""{"port":3389,"banner":"RDP"}""");
        finding.Evidence.ShouldBe("""{"port":3389,"banner":"RDP"}""");
        Should.Throw<ArgumentException>(() => finding.SetEvidence(new string('x', Finding.EvidenceMaxLength + 1)));
    }

    [Fact]
    public void SubdomainSnapshot_ChangesOnlyWhenObservedValuesChange()
    {
        var asset = Host();
        var first = SubdomainMapperScanner.Snapshot(asset);

        asset.ObserveResolved(["certspotter"], ["203.0.113.10"], [], false, false, false, Now.AddDays(1)); // same values, later time, new source
        SubdomainMapperScanner.Snapshot(asset).ShouldBe(first);

        asset.ObserveResolved(["crtsh"], ["203.0.113.99"], [], false, false, false, Now.AddDays(2)); // IP changed
        SubdomainMapperScanner.Snapshot(asset).ShouldNotBe(first);
        SubdomainMapperScanner.Snapshot(asset).ShouldContain("203.0.113.99");
    }

    [Fact]
    public void Observation_HashesItsData()
    {
        var observation = AssetObservation.Record(Host(), null, "subdomain", """{"a":1}""", Now);
        observation.Hash.ShouldBe(AssetObservation.HashOf("""{"a":1}"""));
        observation.Hash.Length.ShouldBe(AssetObservation.HashLength);
    }
}
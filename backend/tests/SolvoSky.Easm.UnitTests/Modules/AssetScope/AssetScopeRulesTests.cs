using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.UnitTests.Modules.AssetScope;

/// <summary>AssetScope finding rules (plan "Subdomain Mapper – logic" and "WHOIS WatchGuard – logic"): worst rule wins.</summary>
public sealed class AssetScopeRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);
    private static readonly Guid OrganizationId = Guid.NewGuid();

    private static Asset Subdomain(string name, bool baseline = true)
    {
        var asset = Asset.Discover(OrganizationId, AssetKind.Subdomain, name, "example.com", null, baseline, Now);
        asset.ObserveResolved(["crtsh"], ["203.0.113.10"], [], false, false, false, Now);
        return asset;
    }

    [Fact]
    public void OnlyNamesWithAnAddressOrADanglingCname_AreHosts()
    {
        var address = System.Net.IPAddress.Parse("203.0.113.10");

        // A DNS server that answers NOERROR with no record for every name made guessed names (dev, gql, tomcat …) "exist".
        SubdomainMapperScanner.IsHost("tomcat.example.com", "example.com", new Resolution(ResolutionKind.Resolved, [], [])).ShouldBeFalse();
        SubdomainMapperScanner.IsHost("www.example.com", "example.com", new Resolution(ResolutionKind.Resolved, [], ["example.com"])).ShouldBeFalse();
        SubdomainMapperScanner.IsHost("www.example.com", "example.com", new Resolution(ResolutionKind.Resolved, [address], [])).ShouldBeTrue();
        SubdomainMapperScanner.IsHost("old.example.com", "example.com", new Resolution(ResolutionKind.Dangling, [], ["gone.azurewebsites.net"])).ShouldBeTrue();
        SubdomainMapperScanner.IsHost("example.com", "example.com", new Resolution(ResolutionKind.Resolved, [], [])).ShouldBeTrue(); // the identifier itself
        SubdomainMapperScanner.IsHost("x.example.com", "example.com", Resolution.NotFound).ShouldBeFalse();
        SubdomainMapperScanner.IsHost("x.example.com", "example.com", Resolution.Unconfirmed).ShouldBeFalse();
    }

    [Theory]
    [InlineData("admin.example.com", true)]
    [InlineData("dev2.example.com", true)]
    [InlineData("api-staging.example.com", true)]
    [InlineData("vpn.eu.example.com", true)]
    [InlineData("contest.example.com", false)]
    [InlineData("latest.example.com", false)]
    [InlineData("www.example.com", false)]
    [InlineData("example.com", false)]
    public void SensitiveNames_MatchWholeTokensOnly(string name, bool sensitive) =>
        SubdomainRules.IsSensitiveName(name, "example.com").ShouldBe(sensitive);

    [Fact]
    public void DanglingCname_IsHigh_AndNamesTheTarget()
    {
        var asset = Asset.Discover(OrganizationId, AssetKind.Subdomain, "shop.example.com", "example.com", null, true, Now);
        asset.ObserveResolved(["crtsh"], [], ["gone.herokudns.com"], false, true, false, Now);

        var result = SubdomainRules.Evaluate(asset);

        result.Severity.ShouldBe(FindingSeverity.High);
        result.Note!.ShouldContain("gone.herokudns.com");
    }

    [Fact]
    public void WildcardMatches_NeverRiseAboveInfo()
    {
        var asset = Asset.Discover(OrganizationId, AssetKind.Subdomain, "admin.example.com", "example.com", null, true, Now);
        asset.ObserveResolved(["crtsh"], ["203.0.113.10"], [], true, false, false, Now);
        asset.RecordProbe(200, null, false, null, null, null, Now);

        SubdomainRules.Evaluate(asset).Severity.ShouldBe(FindingSeverity.Low);
    }

    [Fact]
    public void ReachableAdminHost_IsMedium()
    {
        var asset = Subdomain("jenkins.example.com");
        asset.RecordProbe(null, 200, null, "Dashboard", "nginx", null, Now);

        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Medium, "Non-production / admin host exposed"));
    }

    [Fact]
    public void AdminHost_ThatDoesNotAnswer_IsNotFlaggedAsExposed()
    {
        var asset = Subdomain("jenkins.example.com");
        asset.RecordProbe(null, null, null, null, null, "timeout", Now);

        SubdomainRules.Evaluate(asset).Severity.ShouldBe(FindingSeverity.Low);
    }

    [Fact]
    public void HttpWithoutRedirect_IsMedium()
    {
        var asset = Subdomain("shop.example.com");
        asset.RecordProbe(200, 200, false, null, null, null, Now);
        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Medium, "No HTTPS redirect"));

        asset.RecordProbe(200, null, false, null, null, null, Now);
        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Medium, "Served over HTTP only"));
    }

    [Fact]
    public void PrivateAddressInPublicDns_IsLow()
    {
        var asset = Asset.Discover(OrganizationId, AssetKind.Subdomain, "intra.example.com", "example.com", null, true, Now);
        asset.ObserveResolved(["crtsh"], ["10.0.0.5"], [], false, false, true, Now);

        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Low, "Internal address published in DNS"));
    }

    [Fact]
    public void NewSubdomain_IsInfo_WithANote_AndBecomesActiveAfterSevenDays()
    {
        var asset = Subdomain("blog.example.com", baseline: false);
        asset.State.ShouldBe(AssetState.New);
        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Low, "New subdomain"));

        asset.ObserveResolved([], ["203.0.113.10"], [], false, false, false, Now.Add(Asset.NewPeriod));
        asset.State.ShouldBe(AssetState.Active);
        SubdomainRules.Evaluate(asset).ShouldBe(new RuleResult(FindingSeverity.Low, null));
    }

    [Fact]
    public void BaselineScan_MarksEverythingActive()
    {
        Subdomain("blog.example.com", baseline: true).State.ShouldBe(AssetState.Active);
    }

    [Fact]
    public void MissingName_BecomesInactive_AndComesBack()
    {
        var asset = Subdomain("old.example.com");
        asset.ObserveMissing(Now);
        asset.State.ShouldBe(AssetState.Inactive);
        asset.Addresses.ShouldBeEmpty();

        asset.ObserveResolved([], ["203.0.113.11"], [], false, false, false, Now).ShouldBeTrue();
        asset.State.ShouldBe(AssetState.Active);
    }

    // ── WHOIS WatchGuard ─────────────────────────────────────────────────────────────────────────────

    private static WhoisRecord Whois(
        string? registrar = "Example Registrar",
        string[]? status = null,
        bool? privacy = true,
        string[]? nameServers = null)
    {
        var record = WhoisRecord.Create(OrganizationId, Guid.NewGuid(), "example.com");
        record.Apply(Snapshot(registrar, status, privacy, nameServers), Now.AddDays(-1));
        return record;
    }

    private static WhoisSnapshot Snapshot(string? registrar, string[]? status, bool? privacy, string[]? nameServers) =>
        new(
            WhoisSource.Rdap,
            "rdap.example",
            registrar,
            "9999",
            Now.AddYears(-3),
            Now.AddDays(-10),
            Now.AddYears(1),
            status ?? ["clientTransferProhibited"],
            nameServers ?? ["ns1.example.net", "ns2.example.net"],
            privacy,
            true);

    [Theory]
    [InlineData(-3, FindingSeverity.Critical)]
    [InlineData(0, FindingSeverity.Critical)]
    [InlineData(29, FindingSeverity.Critical)]
    [InlineData(30, FindingSeverity.High)]
    [InlineData(59, FindingSeverity.High)]
    [InlineData(60, FindingSeverity.Low)]
    public void ExpiryBands(int remainingDays, FindingSeverity severity) =>
        WhoisRules.Evaluate(Whois(), remainingDays, Now).Severity.ShouldBe(severity);

    [Fact]
    public void RegistrarChange_IsHigh_ForThirtyDays()
    {
        var record = Whois();
        record.Apply(Snapshot("Other Registrar", null, true, null), Now);

        WhoisRules.Evaluate(record, 300, Now).ShouldBe(new RuleResult(FindingSeverity.High, "Registrar changed (was Example Registrar)"));
        WhoisRules.Evaluate(record, 300, Now.Add(WhoisRules.ChangeAlertPeriod)).Severity.ShouldBe(FindingSeverity.Low);
    }

    [Fact]
    public void NameServerChange_IsHigh()
    {
        var record = Whois();
        record.Apply(Snapshot("Example Registrar", null, true, ["ns1.attacker.example", "ns2.attacker.example"]), Now);

        WhoisRules.Evaluate(record, 300, Now).ShouldBe(new RuleResult(FindingSeverity.High, "Name servers changed"));
    }

    [Fact]
    public void FirstLookup_IsNeverAChange()
    {
        var record = WhoisRecord.Create(OrganizationId, Guid.NewGuid(), "example.com");
        var changes = record.Apply(Snapshot("Example Registrar", null, true, null), Now);

        changes.IsFirst.ShouldBeTrue();
        changes.RegistrarChanged.ShouldBeFalse();
        record.RegistrarChangedAt.ShouldBeNull();
    }

    [Fact]
    public void MissingTransferLock_IsMedium_OnlyWhenTheRegistryPublishesStatusCodes()
    {
        WhoisRules.Evaluate(Whois(status: ["ok"]), 300, Now).Severity.ShouldBe(FindingSeverity.Medium);
        WhoisRules.Evaluate(Whois(status: [], privacy: true), 300, Now).Severity.ShouldBe(FindingSeverity.Low);
        WhoisRules.Evaluate(Whois(status: ["serverTransferProhibited"]), 300, Now).Severity.ShouldBe(FindingSeverity.Low);
    }

    [Fact]
    public void PrivacyOff_IsLow()
    {
        WhoisRules.Evaluate(Whois(privacy: false), 300, Now)
            .ShouldBe(new RuleResult(FindingSeverity.Low, "WHOIS privacy off: registrant details are public"));
    }

    [Fact]
    public void UnknownExpiry_IsInfo_WithANote()
    {
        var record = WhoisRecord.Create(OrganizationId, Guid.NewGuid(), "example.com");
        record.Apply(Snapshot("Example Registrar", null, true, null) with { ExpiresAt = null }, Now);

        WhoisRules.Evaluate(record, null, Now).ShouldBe(new RuleResult(FindingSeverity.Low, "Expiry date not published by the registry"));
    }

    // ── Candidate names (scope) ──────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("API.Example.com", "api.example.com")]
    [InlineData("*.shop.example.com", "shop.example.com")]
    [InlineData("example.com", "example.com")]
    public void CandidateNames_AreNormalised(string raw, string expected)
    {
        CandidateNames.TryNormalize(raw, "example.com", out var name).ShouldBeTrue();
        name.ShouldBe(expected);
    }

    [Theory]
    [InlineData("evil-example.com")]
    [InlineData("example.com.attacker.net")]
    [InlineData("a.*.example.com")]
    [InlineData("user@example.com")]
    [InlineData("http://www.example.com/")]
    [InlineData("")]
    [InlineData(null)]
    public void CandidateNames_OutsideTheVerifiedDomain_AreRejected(string? raw) =>
        CandidateNames.TryNormalize(raw, "example.com", out _).ShouldBeFalse();
}
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.Waflyzer;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.SurfaceWatch;

/// <summary>SurfaceWatch › WAFlyzer: vendor signatures, the blocking test and the rules.</summary>
public sealed class WaflyzerTests
{
    private const string Host = "www.example.com";

    [Fact]
    public void Vendors_AreReadFromHeadersAndCookieNames()
    {
        var page = Page(200, headers: new() { ["cf-ray"] = "8a1b2c3d4e-BOM", ["server"] = "cloudflare" }, cookies: ["incap_ses_123_456", "TS01a2b3c4", "session"]);

        var found = WafSignatures.FromResponse(page);

        found.Select(f => f.Vendor).Distinct().ShouldBe(["Cloudflare", "Imperva Incapsula", "F5 BIG-IP ASM"], ignoreOrder: true);
        found.ShouldAllBe(f => f.Kind == EdgeKind.Waf);
    }

    [Fact]
    public void CdnMarkers_AreNotAFirewall_AndPlainServersAreNothing()
    {
        WafSignatures.FromResponse(Page(200, headers: new() { ["x-amz-cf-id"] = "abc" })).Single().Kind.ShouldBe(EdgeKind.Cdn);
        WafSignatures.FromResponse(Page(200, headers: new() { ["server"] = "nginx" }, cookies: ["TS"])).ShouldBeEmpty();
        WafSignatures.FromCnames(["www.example.com.edgekey.net.", "e1.a.akamaiedge.net"]).ShouldAllBe(f => f.Vendor == "Akamai" && f.Kind == EdgeKind.Cdn);
        WafSignatures.FromCnames(["x.incapdns.net"]).Single().Vendor.ShouldBe("Imperva Incapsula");
    }

    [Fact]
    public void BlockingTest_ComparesWithTheNormalAnswer()
    {
        var ok = Page(200);
        WafRules.WasBlocked(ok, Page(403)).ShouldBe(true);
        WafRules.WasBlocked(ok, Page(406)).ShouldBe(true);
        WafRules.WasBlocked(ok, Page(200)).ShouldBe(false);
        WafRules.WasBlocked(ok, PageResult.Failed("unreachable")).ShouldBe(true); // connection dropped
        WafRules.WasBlocked(ok, PageResult.Failed("timeout")).ShouldBeNull();
        WafRules.WasBlocked(ok, Page(200, html: "The requested URL was rejected. Please consult with your administrator.")).ShouldBe(true);
        WafRules.WasBlocked(Page(403), Page(403)).ShouldBeNull(); // the normal request is blocked too
        WafRules.WasBlocked(Page(502), Page(403)).ShouldBeNull();
    }

    [Fact]
    public void Firewall_ThatBlocks_IsLow()
    {
        var outcome = WafRules.Evaluate(Host, [new EdgeSighting("Cloudflare", EdgeKind.Waf, "cf-ray header")], Page(200), Page(403))!;

        outcome.Waf.ShouldBe(WafRules.Detected);
        outcome.Blocking.ShouldBe(WafRules.Blocking);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["vendor"].Text.ShouldBe("Cloudflare");
        outcome.Evidence.Columns["asset"].Text.ShouldBe(Host);
        outcome.Evidence.Facets!["waf"].ShouldBe([WafRules.Detected]);
    }

    [Fact]
    public void Firewall_ThatDoesNotBlock_IsMedium()
    {
        var outcome = WafRules.Evaluate(Host, [new EdgeSighting("Cloudflare", EdgeKind.Waf, "cf-ray header")], Page(200), Page(200))!;

        outcome.Blocking.ShouldBe(WafRules.NotBlocking);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Medium);
    }

    [Fact]
    public void NoFirewall_AndTheTestReachedTheSite_IsHigh_EvenBehindACdn()
    {
        var plain = WafRules.Evaluate(Host, [], Page(200), Page(200))!;
        plain.Waf.ShouldBe(WafRules.NotDetected);
        plain.Rule.Severity.ShouldBe(FindingSeverity.High);
        plain.Evidence.Columns["vendor"].Text.ShouldBe("—");
        plain.Evidence.Facets!["vendor"].ShouldBe(["None"]);

        var cdn = WafRules.Evaluate(Host, [new EdgeSighting("Amazon CloudFront", EdgeKind.Cdn, "x-amz-cf-id header")], Page(200), Page(200))!;
        cdn.Waf.ShouldBe(WafRules.NotDetected);
        cdn.Rule.Severity.ShouldBe(FindingSeverity.High);
        cdn.Evidence.Columns["vendor"].Text.ShouldBe("Amazon CloudFront");
    }

    [Fact]
    public void BlockedByAnUnknownProduct_IsStillAFirewall()
    {
        var outcome = WafRules.Evaluate(Host, [], Page(200), Page(406))!;

        outcome.Waf.ShouldBe(WafRules.Detected);
        outcome.Evidence.Columns["vendor"].Text.ShouldBe(WafRules.UnknownVendor);
    }

    [Fact]
    public void BlockPage_NamesTheVendor()
    {
        var outcome = WafRules.Evaluate(Host, [], Page(200), Page(403, html: "<title>Attention Required! | Cloudflare</title>"))!;

        outcome.Evidence.Columns["vendor"].Text.ShouldBe("Cloudflare");
    }

    [Fact]
    public void WithoutTheTest_NoFirewall_IsMedium()
    {
        var outcome = WafRules.Evaluate(Host, [], Page(200), probe: null)!;

        outcome.Blocking.ShouldBe(WafRules.NotTested);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Medium);
    }

    [Fact]
    public void UnreachableOrErrorSites_AreNotJudged()
    {
        WafRules.Evaluate(Host, [], PageResult.Failed("timeout"), null).ShouldBeNull();
        WafRules.Evaluate(Host, [], Page(500), null).ShouldBeNull();
        WafRules.Evaluate(Host, [], Page(403), null).ShouldBeNull();

        // A challenge page on the normal request still shows the firewall.
        WafRules.Evaluate(Host, [], Page(403, html: "Incapsula incident ID: 123"), null)!.Waf.ShouldBe(WafRules.Detected);
    }

    [Fact]
    public void TheTestRequest_StaysOnTheHomePage()
    {
        WafRules.ProbePath.ShouldStartWith("/?");
        new Uri(new Uri("https://www.example.com"), WafRules.ProbePath).AbsolutePath.ShouldBe("/");
    }

    private static PageResult Page(int status, Dictionary<string, string>? headers = null, string[]? cookies = null, string html = "") =>
        new(new Uri("https://www.example.com/"), status, headers ?? new Dictionary<string, string>(StringComparer.Ordinal), cookies ?? [], html, null, null, null);
}
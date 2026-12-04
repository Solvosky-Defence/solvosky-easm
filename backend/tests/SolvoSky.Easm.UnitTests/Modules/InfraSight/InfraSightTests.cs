using System.Text;

using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.InfraSight;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;
using SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.InfraSight;

/// <summary>InfraSight: technology detection, end-of-life verdicts, passive DNS parsing and the Historic IP rules.</summary>
public sealed class InfraSightTests
{
    private static readonly DateOnly Today = new(2026, 12, 3);
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 6, 0, 0, TimeSpan.Zero);

    private static PageResult Page(Dictionary<string, string> headers, string html = "", params string[] cookies) =>
        new(new Uri("https://www.example.com/"), 200, headers, cookies, html, null, "Let's Encrypt", null);

    [Fact]
    public void Detector_ReadsHeadersCookiesHtmlAndImpliedTechnologies()
    {
        var page = Page(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["server"] = "nginx/1.18.0", ["x-powered-by"] = "PHP/8.0.30" },
            """<meta name="generator" content="WordPress 6.2.1"><script src="/wp-includes/js/jquery/jquery.min.js?ver=3.6.4"></script>""");

        var techs = TechDetector.Detect(page, []);

        techs.Single(t => t.Name == "WordPress").Version.ShouldBe("6.2.1");
        techs.Single(t => t.Name == "PHP").Version.ShouldBe("8.0.30");
        techs.Single(t => t.Name == "Nginx").Version.ShouldBe("1.18.0");
        techs.Single(t => t.Name == "jQuery").Version.ShouldBe("3.6.4");
        techs.Single(t => t.Name == "MySQL").FoundIn.ShouldBe("implied by WordPress");
        techs[0].Category.ShouldBe("CMS"); // most specific category first
    }

    [Fact]
    public void Detector_UsesCnameAndCookieNamesOnly()
    {
        var page = Page(new Dictionary<string, string>(StringComparer.Ordinal), string.Empty, "JSESSIONID");

        var techs = TechDetector.Detect(page, ["d111111abcdef8.cloudfront.net"]);

        techs.Select(t => t.Name).ShouldBe(["Java", "Amazon CloudFront"], ignoreOrder: true);
        techs.Single(t => t.Name == "Java").Snippet.ShouldBe("Set-Cookie: JSESSIONID=…"); // the value is never kept
    }

    [Fact]
    public void EndOfLife_VerdictsFollowTheReleaseCycles()
    {
        var cycles = EndOfLifeCatalog.Parse(Encoding.UTF8.GetBytes("""
            [{"cycle":"8.4","eol":"2028-12-31","latest":"8.4.28"},
             {"cycle":"8.0","eol":"2023-11-26","latest":"8.0.30"},
             {"cycle":"5.6","eol":true,"latest":"5.6.40"}]
            """));

        EndOfLifeCatalog.Evaluate("8.0.30", cycles, Today).Status.ShouldBe("End-of-life");
        EndOfLifeCatalog.Evaluate("5.6.1", cycles, Today).Status.ShouldBe("End-of-life");
        EndOfLifeCatalog.Evaluate("8.4.20", cycles, Today).Status.ShouldBe("Outdated");
        EndOfLifeCatalog.Evaluate("8.4.28", cycles, Today).Status.ShouldBe("Up to date");
        EndOfLifeCatalog.Evaluate("8.4", cycles, Today).Status.ShouldBe("Supported");
        EndOfLifeCatalog.Evaluate(null, cycles, Today).Status.ShouldBe("Version hidden");
        EndOfLifeCatalog.Evaluate("9.1", cycles, Today).Status.ShouldBe("Unknown release");
        EndOfLifeCatalog.Compare("1.25.10", "1.25.9").ShouldBePositive();
    }

    [Fact]
    public void TechStack_TwoEndOfLifeComponents_AreCritical()
    {
        var page = Page(new Dictionary<string, string>(StringComparer.Ordinal) { ["x-powered-by"] = "PHP/8.0.30" });
        var php = new DetectedTech("PHP", "Programming language", "8.0.30", "X-Powered-By header", "X-Powered-By: PHP/8.0.30", "php");
        var jquery = new DetectedTech("jQuery", "JavaScript library", "1.12.4", "page HTML", "jquery-1.12.4.min.js", "jquery");
        var eol = new VersionVerdict("End-of-life", "bad", "8.0", new DateOnly(2023, 11, 26), "8.0.30");

        var outcome = TechStackRules.Evaluate(page, [(php, eol), (jquery, eol with { Cycle = "1" })]);

        outcome.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        outcome.Evidence.Summary.ShouldBe("PHP 8.0.30 and jQuery 1.12.4 are end-of-life");
        outcome.Evidence.Columns["technology"].Items!.ShouldBe(["PHP 8.0.30", "jQuery 1.12.4"]);
        outcome.Evidence.Facets!["versionState"].ShouldBe(["End-of-life"]);
    }

    [Fact]
    public void PassiveDns_KeepsPublicAddressesOfTheDomainOnly()
    {
        var records = PassiveDnsClient.Parse(Encoding.UTF8.GetBytes("""
            {"passive_dns":[
              {"hostname":"www.example.com","address":"203.0.114.10","record_type":"A","first":"2024-01-01T00:00:00","last":"2025-06-01T00:00:00"},
              {"hostname":"www.example.com","address":"10.0.0.5","record_type":"A"},
              {"hostname":"evil.test","address":"8.8.8.8","record_type":"A"},
              {"hostname":"mail.example.com","address":"mx.example.com","record_type":"CNAME"}]}
            """), "example.com");

        records.Count.ShouldBe(1);
        records[0].Host.ShouldBe("www.example.com");
        records[0].LastSeen.ShouldBe(new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void HistoricIp_ExposedOriginBehindCdn_IsHigh()
    {
        var facts = new HostFacts(
            "www.example.com",
            new HashSet<string>(StringComparer.Ordinal) { "104.16.1.1" },
            [],
            [
                new IpHistory("104.16.1.1", Now.AddDays(-100), Now, ["current DNS (both resolvers)"]),
                new IpHistory("88.99.1.2", Now.AddDays(-900), Now.AddDays(-120), ["passive DNS (AlienVault OTX)"]),
            ],
            new Dictionary<string, IpPlace>(StringComparer.Ordinal)
            {
                ["104.16.1.1"] = new("San Francisco, United States", "US", "Cloudflare, Inc.", "AS13335"),
                ["88.99.1.2"] = new("Falkenstein, Germany", "DE", "Hetzner Online GmbH", "AS24940"),
            });

        HistoricIpRules.EdgeProvider(facts).ShouldBe("Cloudflare");
        var outcomes = HistoricIpRules.Evaluate(facts, new Dictionary<string, string>(StringComparer.Ordinal) { ["88.99.1.2"] = "HTTPS 200" }, Now);

        outcomes.Single(o => o.Ip == "88.99.1.2").Rule.Severity.ShouldBe(FindingSeverity.High);
        outcomes.Single(o => o.Ip == "104.16.1.1").Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcomes.Single(o => o.Ip == "88.99.1.2").Evidence.Facets!["exposure"].ShouldBe(["Exposed"]);
    }

    [Fact]
    public void HistoricIp_RecentMoveToAnotherCountry_IsMedium()
    {
        var facts = new HostFacts(
            "app.example.com",
            new HashSet<string>(StringComparer.Ordinal) { "13.200.1.1" },
            [],
            [
                new IpHistory("13.200.1.1", Now.AddDays(-5), Now, ["current DNS (both resolvers)"]),
                new IpHistory("88.99.1.2", Now.AddDays(-400), Now.AddDays(-6), ["earlier scans"]),
            ],
            new Dictionary<string, IpPlace>(StringComparer.Ordinal)
            {
                ["13.200.1.1"] = new("Mumbai, India", "IN", "Amazon.com, Inc.", "AS16509"),
                ["88.99.1.2"] = new("Falkenstein, Germany", "DE", "Hetzner Online GmbH", "AS24940"),
            });

        var current = HistoricIpRules.Evaluate(facts, new Dictionary<string, string>(StringComparer.Ordinal), Now).Single(o => o.Ip == "13.200.1.1");

        current.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        current.Rule.Note!.ShouldStartWith("Hosting moved from Falkenstein, Germany");
    }

    [Fact]
    public void EvidenceColumns_ReadItemListsAndFacets()
    {
        const string Evidence = """{"summary":"PHP 8.0 is end-of-life","columns":{"technology":{"text":"PHP 8.0","tone":"bad","items":["PHP 8.0","Nginx"]}},"facets":{"category":"CMS","technology":["PHP","Nginx"],"bad key!":"x"}}""";
        var row = new FindingRawRow(
            Guid.NewGuid(), "IS-TS-2612-0001", "infrasight", "tech-stack", FindingSeverity.High, FindingStatus.Open,
            "example.com", null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0, "example.com", AssetState.Active, [], null, null, null, null)
        { Evidence = Evidence };
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);

        TechStackColumns.Fill(data, row);

        ((IEnumerable<string>)data["technology"]!).ShouldBe(["PHP 8.0", "Nginx"]);
        data["technologyTone"].ShouldBe("bad");
        EvidenceColumns.Facets(Evidence, TechStackColumns.Groups).Keys.ShouldBe(["category", "technology"], ignoreOrder: true);
        EvidenceColumns.Facets(Evidence, HistoricIpColumns.Groups).ShouldBeEmpty(); // another sub-module's groups are never read
    }
}

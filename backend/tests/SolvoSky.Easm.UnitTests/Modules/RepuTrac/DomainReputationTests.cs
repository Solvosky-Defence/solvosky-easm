using System.Text;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.UnitTests.Modules.RepuTrac;

/// <summary>RepuTrac › Domain Reputation: domain blocklist queries and answers, and the trust-score rules.</summary>
public sealed class DomainReputationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 0, 0, 0, TimeSpan.Zero);
    private static readonly DnsBlocklist Surbl = DomainBlocklists.For(null).Single();
    private static readonly DnsBlocklist Dbl = DomainBlocklists.For("abcdefghijklmnopqrstuvwxyz").First();

    [Fact]
    public void Lists_AndQueryNames()
    {
        DomainBlocklists.For(null).Select(l => l.Name).ShouldBe([DomainBlocklists.Surbl]);
        DomainBlocklists.For("not a key!").ShouldNotContain(l => l.Spamhaus);
        Dbl.Name.ShouldBe(DomainBlocklists.SpamhausDbl);
        Dbl.Zone.ShouldBe("abcdefghijklmnopqrstuvwxyz.dbl.dq.spamhaus.net");
        Dbl.DisplayZone.ShouldBe("dbl.dq.spamhaus.net");

        DomainBlocklists.QueryName(" Example.COM. ", "multi.surbl.org").ShouldBe("example.com.multi.surbl.org");
        DomainBlocklists.TestName(Surbl).ShouldBe("test.surbl.org.multi.surbl.org");
        DomainBlocklists.TestName(Dbl).ShouldBe("dbltest.com.abcdefghijklmnopqrstuvwxyz.dbl.dq.spamhaus.net");
    }

    [Fact]
    public void Answers_AreReadSafely()
    {
        DomainBlocklists.Interpret(Surbl, new DnsResponse(DnsOutcome.NxDomain, [])).Answer.ShouldBe(ZoneAnswer.NotListed);
        DomainBlocklists.Interpret(Surbl, DnsResponse.Failed).Answer.ShouldBe(ZoneAnswer.Unavailable);

        // SURBL "resolver blocked", Spamhaus errors and "IP query", and answers outside 127.0.0.0/8 are never a listing.
        DomainBlocklists.Interpret(Surbl, Answer("127.0.0.1")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        DomainBlocklists.Interpret(Dbl, Answer("127.255.255.254")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        DomainBlocklists.Interpret(Dbl, Answer("127.0.1.255")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        DomainBlocklists.Interpret(Dbl, Answer("127.0.0.2")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        DomainBlocklists.Interpret(Surbl, Answer("192.0.2.10")).Answer.ShouldBe(ZoneAnswer.Unavailable);
    }

    [Fact]
    public void Codes_AreDecoded()
    {
        DomainBlocklists.Interpret(Dbl, Answer("127.0.1.2")).Hits.Single().Impact.ShouldBe(ListImpact.Major);
        DomainBlocklists.Interpret(Dbl, Answer("127.0.1.4")).Hits.Single().Impact.ShouldBe(ListImpact.Critical);
        DomainBlocklists.Interpret(Dbl, Answer("127.0.1.102")).Hits.Single().Impact.ShouldBe(ListImpact.Major);
        DomainBlocklists.Interpret(Dbl, Answer("127.0.1.106")).Hits.Single().Impact.ShouldBe(ListImpact.Critical);

        // SURBL test entry: every bit set.
        var test = DomainBlocklists.Interpret(Surbl, Answer("127.0.0.126"));
        test.Answer.ShouldBe(ZoneAnswer.Listed);
        test.Hits.Select(h => h.Impact).ShouldBe([ListImpact.Critical, ListImpact.Critical, ListImpact.Major, ListImpact.Major, ListImpact.Minor]);
        DomainBlocklists.Interpret(Surbl, Answer("127.0.0.8")).Hits.Single().Category.ShouldBe("Phishing (PH)");
    }

    [Fact]
    public void CleanDomain_IsTrusted()
    {
        var outcome = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", "Spoof-protected", Now.AddYears(-5))!;

        outcome.Reputation.ShouldBe(DomainReputationRules.Clean);
        outcome.Score.ShouldBe(100);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["blacklists"].Text.ShouldBe("0");
        outcome.Evidence.Columns["ssl"].Text.ShouldBe("Valid");
        outcome.Evidence.Facets!["lists"].ShouldBe(["None"]);
        outcome.Evidence.Facets!["ssl"].ShouldBe([DomainReputationRules.Secure]);
    }

    [Fact]
    public void Listings_DecideSeverity_AndLowerTheScore()
    {
        var phishing = Evaluate([Listed(Dbl, "127.0.1.4"), new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null)!;
        phishing.Reputation.ShouldBe(DomainReputationRules.Listed);
        phishing.Score.ShouldBe(20);
        phishing.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        phishing.Evidence.Facets!["lists"].ShouldBe([DomainBlocklists.SpamhausDbl]);

        var twoLists = Evaluate([Listed(Dbl, "127.0.1.2"), Listed(Surbl, "127.0.0.32")], null, null, null)!;
        twoLists.Score.ShouldBe(30);
        twoLists.Rule.Severity.ShouldBe(FindingSeverity.High);
        twoLists.Evidence.Columns["blacklists"].Text.ShouldBe("2");
    }

    [Fact]
    public void OtherSignals_LowerTheScore_WithoutAListing()
    {
        var outcome = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Expired", "Spoofable", Now.AddDays(-10))!;

        outcome.Reputation.ShouldBe(DomainReputationRules.Clean);
        outcome.Score.ShouldBe(50);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        outcome.Evidence.Facets!["ssl"].ShouldBe([DomainReputationRules.Insecure]);

        Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], null, null, null)!.Evidence.Facets!["ssl"]
            .ShouldBe([DomainReputationRules.Unknown]);
    }

    [Fact]
    public void NoSourceAnswered_KeepsTheLastResult()
    {
        Evaluate([new ListCheck(Surbl, BlocklistResult.Unavailable)], "Valid", null, null).ShouldBeNull();

        // One working source is enough for a result.
        Evaluate([new ListCheck(Surbl, BlocklistResult.Unavailable)], "Valid", null, null, phishing: PhishingCheck.NotListed)!
            .Reputation.ShouldBe(DomainReputationRules.Clean);
    }

    [Fact]
    public void UrlhausAnswer_IsParsed()
    {
        const string json = """
            {"query_status":"ok","urlhaus_reference":"https://urlhaus.abuse.ch/host/example.com/","host":"example.com",
             "firstseen":"2026-11-01 10:00:00 UTC","url_count":"3",
             "urls":[{"url_status":"online","date_added":"2026-12-01 08:30:00 UTC","threat":"malware_download"},
                     {"url_status":"offline","date_added":"2026-11-01 10:00:00 UTC","threat":"malware_download"}]}
            """;

        var report = UrlhausClient.Parse(Encoding.UTF8.GetBytes(json))!;

        report.Total.ShouldBe(3);
        report.Online.ShouldBe(1);
        report.LatestAdded.ShouldBe(new DateTimeOffset(2026, 12, 1, 8, 30, 0, TimeSpan.Zero));
        report.Threats.ShouldBe(["malware download"]);
        report.Reference.ShouldBe("https://urlhaus.abuse.ch/host/example.com/");

        UrlhausClient.Parse(Encoding.UTF8.GetBytes("""{"query_status":"no_results"}"""))!.Total.ShouldBe(0);
        UrlhausClient.Parse(Encoding.UTF8.GetBytes("""{"query_status":"unknown_auth_key"}""")).ShouldBeNull();
        UrlhausClient.Parse(Encoding.UTF8.GetBytes("""{"query_status":"ok","urlhaus_reference":"https://evil.test/x","url_count":"0","urls":[]}"""))!
            .Reference.ShouldBeNull();
    }

    [Fact]
    public void UrlhausFindings_DependOnWhetherTheUrlsAreOnline()
    {
        var online = new UrlhausReport(3, 1, Now.AddDays(-2), ["malware download"], null);
        var recent = new UrlhausReport(2, 0, Now.AddDays(-20), [], null);
        var old = new UrlhausReport(2, 0, Now.AddYears(-2), [], null);

        var serving = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null, urlhaus: Found(online))!;
        serving.Score.ShouldBe(20);
        serving.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        serving.Evidence.Facets!["lists"].ShouldBe([DomainReputationRules.UrlhausName]);

        var offline = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null, urlhaus: Found(recent))!;
        offline.Score.ShouldBe(70);
        offline.Rule.Severity.ShouldBe(FindingSeverity.Medium);

        // Old, offline history is shown but costs nothing.
        var history = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null, urlhaus: Found(old))!;
        history.Score.ShouldBe(100);
        history.Reputation.ShouldBe(DomainReputationRules.Clean);
        history.Evidence.Checks.ShouldContain(c => c.Name == "URLhaus (abuse.ch)" && c.Status == "History");
    }

    [Fact]
    public void PhishingList_MatchesTheDomainOrAParent_AndIgnoresJunk()
    {
        var list = PhishingDomainList.Parse("# phishunt\nBad-Login.Example\n0.0.0.0 fake-bank.test\nnot a domain!\n\n10.0.0.1\n");

        list.ShouldBe(new HashSet<string>(StringComparer.Ordinal) { "bad-login.example", "fake-bank.test" }, ignoreOrder: true);
        PhishingDomainList.Match(list, "secure.bad-login.example").ShouldBe("bad-login.example");
        PhishingDomainList.Match(list, "fake-bank.test.").ShouldBe("fake-bank.test");
        PhishingDomainList.Match(list, "example").ShouldBeNull();
        PhishingDomainList.Match(list, "login.example").ShouldBeNull();

        var listed = Evaluate([new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null, phishing: new PhishingCheck(true, "bad-login.example"))!;
        listed.Score.ShouldBe(40);
        listed.Rule.Severity.ShouldBe(FindingSeverity.High);
        listed.Evidence.Facets!["lists"].ShouldBe([DomainReputationRules.PhishuntName]);
    }

    [Fact]
    public void OnlySourcesThatDetectedSomething_AreNamed()
    {
        var clean = Evaluate([new ListCheck(Dbl, BlocklistResult.NotListed), new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null)!;
        clean.Evidence.Checks.ShouldNotContain(c => c.Name == DomainBlocklists.SpamhausDbl || c.Name == DomainBlocklists.Surbl);
        clean.Evidence.Checks.Single(c => c.Name == "Blacklist status").Status.ShouldBe("Not listed");
        clean.Issue.ShouldBeNull();

        var listed = Evaluate([Listed(Dbl, "127.0.1.4"), new ListCheck(Surbl, BlocklistResult.NotListed)], "Valid", null, null)!;
        listed.Evidence.Checks.ShouldContain(c => c.Name == DomainBlocklists.SpamhausDbl && c.Status == "Listed");
        listed.Evidence.Checks.ShouldNotContain(c => c.Name == DomainBlocklists.Surbl);
        listed.Evidence.Columns["where"].Text.ShouldBe($"Listed on {DomainBlocklists.SpamhausDbl}");
    }

    [Fact]
    public void Subdomains_AreCounted_AndAListedOneLowersTheDomainsScore()
    {
        var clean = EvaluateWithSubdomains(new SubdomainCheck(150, []));
        clean.Score.ShouldBe(100);
        clean.Reputation.ShouldBe(DomainReputationRules.Clean);
        clean.Evidence.Columns["where"].Text.ShouldBe("150 subdomains checked");

        var listed = EvaluateWithSubdomains(new SubdomainCheck(150, [new ListedSubdomain("blog.example.com", "Phishing", ListImpact.Critical)]));
        listed.Score.ShouldBe(60);
        listed.Reputation.ShouldBe(DomainReputationRules.SubdomainListed);
        listed.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        listed.Evidence.Columns["blacklists"].Text.ShouldBe("0"); // the domain itself is on no list
        listed.Evidence.Columns["where"].Text.ShouldBe("1 subdomain listed");
        listed.Evidence.Checks.Single(c => c.Name == "Subdomains").Lines.ShouldContain("blog.example.com: Phishing");
    }

    [Fact]
    public void SubdomainListing_IsNotARepeatOfItsDomainsListing()
    {
        var listed = Listed(Dbl, "127.0.1.2").Result;
        var abused = Listed(Dbl, "127.0.1.104").Result;

        // The list answers for every name below a listed domain: the same listing, shown once on the domain.
        DomainReputationRules.OwnListing(Listed(Dbl, "127.0.1.2").Result, listed).Answer.ShouldBe(ZoneAnswer.NotListed);

        // Only the subdomain is listed, or it is listed for another reason.
        DomainReputationRules.OwnListing(abused, BlocklistResult.NotListed).Hits.ShouldBe(abused.Hits);
        DomainReputationRules.OwnListing(abused, listed).Hits.ShouldBe(abused.Hits);

        // Without an answer for the domain (or for the subdomain) nothing is claimed.
        DomainReputationRules.OwnListing(abused, BlocklistResult.Unavailable).Answer.ShouldBe(ZoneAnswer.Unavailable);
        DomainReputationRules.OwnListing(BlocklistResult.Unavailable, listed).Answer.ShouldBe(ZoneAnswer.Unavailable);
    }

    [Fact]
    public void ListedSubdomain_NamesItsDomain()
    {
        var outcome = DomainReputationRules.Evaluate(new DomainReputationFacts(
            "blog.example.com", [Listed(Dbl, "127.0.1.104")], UrlhausLookup.NotConfigured, PhishingCheck.NotListed, "Valid", null, null, Now, Parent: "example.com"))!;

        outcome.Reputation.ShouldBe(DomainReputationRules.Listed);
        outcome.Issue.ShouldNotBeNull();
        outcome.Evidence.Columns["where"].Text.ShouldBe($"Subdomain of example.com · Listed on {DomainBlocklists.SpamhausDbl}");
        outcome.Evidence.Checks.ShouldNotContain(c => c.Name == "Domain age (WHOIS)");
    }

    private static DomainReputationOutcome EvaluateWithSubdomains(SubdomainCheck subdomains) =>
        DomainReputationRules.Evaluate(new DomainReputationFacts(
            "example.com", [new ListCheck(Surbl, BlocklistResult.NotListed)], UrlhausLookup.NotConfigured, PhishingCheck.NotListed, "Valid", null, null, Now, Subdomains: subdomains))!;

    private static UrlhausLookup Found(UrlhausReport report) => new(UrlhausStatus.Found, report);

    private static DomainReputationOutcome? Evaluate(
        ListCheck[] lists,
        string? cert,
        string? mail,
        DateTimeOffset? registered,
        UrlhausLookup? urlhaus = null,
        PhishingCheck? phishing = null) =>
        DomainReputationRules.Evaluate(new DomainReputationFacts(
            "example.com",
            lists,
            urlhaus ?? UrlhausLookup.NotConfigured,
            phishing ?? PhishingCheck.NotChecked,
            cert,
            mail,
            registered,
            Now));

    private static ListCheck Listed(DnsBlocklist list, string code) => new(list, DomainBlocklists.Interpret(list, Answer(code)));

    private static DnsResponse Answer(params string[] codes) =>
        new(DnsOutcome.NoError, [.. codes.Select(c => new DnsAnswer("example.com.zone.test", DnsRecordType.A, c))]);
}
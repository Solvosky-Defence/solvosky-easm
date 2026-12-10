using System.Net;
using System.Text;

using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.UnitTests.Modules.RepuTrac;

/// <summary>RepuTrac › IP Reputation: blocklist queries and answers, the data sources' parsers and the rules.</summary>
public sealed class IpReputationTests
{
    private static readonly DnsBlocklist SpamCop = Blocklists.For(null).Single(l => l.Name == "SpamCop");
    private static readonly DnsBlocklist Psbl = Blocklists.For(null).Single(l => l.Name == "PSBL");
    private static readonly DnsBlocklist Spamhaus = Blocklists.For("abcdefghijklmnopqrstuvwxyz").Single(l => l.Spamhaus);

    [Fact]
    public void QueryName_ReversesIpv4_AndSkipsIpv6()
    {
        Blocklists.QueryName(IPAddress.Parse("203.0.113.5"), "bl.spamcop.net").ShouldBe("5.113.0.203.bl.spamcop.net");
        Blocklists.QueryName(IPAddress.Parse("::ffff:203.0.113.5"), "x.test").ShouldBe("5.113.0.203.x.test");
        Blocklists.QueryName(IPAddress.Parse("2001:db8::1"), "x.test").ShouldBeNull();
        Blocklists.TestName("bl.spamcop.net").ShouldBe("2.0.0.127.bl.spamcop.net");
    }

    [Fact]
    public void Spamhaus_IsUsedOnlyWithAValidKey_AndTheKeyIsNeverShown()
    {
        Blocklists.For(null).ShouldNotContain(l => l.Spamhaus);
        Blocklists.For("not a key!").ShouldNotContain(l => l.Spamhaus);
        Spamhaus.Zone.ShouldBe("abcdefghijklmnopqrstuvwxyz.zen.dq.spamhaus.net");
        Spamhaus.DisplayZone.ShouldBe("zen.dq.spamhaus.net");
        Blocklists.ValidDqsKey(" ABCdef1234567890 ").ShouldBe("abcdef1234567890");
        Blocklists.ValidDqsKey("short").ShouldBeNull();
    }

    [Fact]
    public void Answers_AreReadSafely()
    {
        Blocklists.Interpret(SpamCop, new DnsResponse(DnsOutcome.NxDomain, [])).Answer.ShouldBe(ZoneAnswer.NotListed);
        Blocklists.Interpret(SpamCop, new DnsResponse(DnsOutcome.NoError, [])).Answer.ShouldBe(ZoneAnswer.NotListed);
        Blocklists.Interpret(SpamCop, DnsResponse.Failed).Answer.ShouldBe(ZoneAnswer.Unavailable);

        // A refusal code or an answer outside 127.0.0.0/8 is never a listing.
        Blocklists.Interpret(Spamhaus, Answer("127.255.255.254")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        Blocklists.Interpret(SpamCop, Answer("192.0.2.10")).Answer.ShouldBe(ZoneAnswer.Unavailable);
        Blocklists.Interpret(SpamCop, Answer("127.0.0.1")).Answer.ShouldBe(ZoneAnswer.Unavailable);

        var spam = Blocklists.Interpret(SpamCop, Answer("127.0.0.2"));
        spam.Answer.ShouldBe(ZoneAnswer.Listed);
        spam.Hits.Single().Impact.ShouldBe(ListImpact.Minor);
    }

    [Fact]
    public void SpamhausCodes_AreDecoded()
    {
        var zen = Blocklists.Interpret(Spamhaus, Answer("127.0.0.2", "127.0.0.4", "127.0.0.10"));
        zen.Answer.ShouldBe(ZoneAnswer.Listed);
        zen.Hits.Select(h => h.Impact).ShouldBe([ListImpact.Major, ListImpact.Major, ListImpact.Info]);
        Blocklists.Interpret(Spamhaus, Answer("127.0.0.9")).Hits.Single().Impact.ShouldBe(ListImpact.Critical);
    }

    [Fact]
    public void FeodoList_KeepsPublicAddressesOnly()
    {
        // Private (10.x) and documentation (203.0.113.x) addresses are never public, so they are dropped.
        var list = FeodoTrackerList.Parse("# Feodo Tracker\r\n8.8.4.4\r\n10.0.0.1\r\n203.0.113.7\r\nnot-an-ip\r\n\r\n1.0.0.1\r\n");
        list.ShouldBe(new HashSet<string>(StringComparer.Ordinal) { "8.8.4.4", "1.0.0.1" }, ignoreOrder: true);
    }

    [Fact]
    public void AbuseIpDbAnswer_IsParsed()
    {
        const string json = """
            {"data":{"ipAddress":"203.0.113.7","isPublic":true,"abuseConfidenceScore":87,"countryCode":"in",
             "usageType":"Data Center/Web Hosting/Transit","isp":"Example Hosting","totalReports":42,"numDistinctUsers":9,
             "lastReportedAt":"2026-12-01T10:15:00+00:00","isWhitelisted":false}}
            """;

        var report = AbuseIpDbClient.Parse(Encoding.UTF8.GetBytes(json))!;

        report.Score.ShouldBe(87);
        report.CountryCode.ShouldBe("IN");
        report.Reports.ShouldBe(42);
        report.Reporters.ShouldBe(9);
        report.LastReportedAt.ShouldNotBeNull();
        AbuseIpDbClient.Parse(Encoding.UTF8.GetBytes("""{"errors":[{"detail":"bad key"}]}""")).ShouldBeNull();
    }

    [Fact]
    public void CleanAddress_IsLow_WithScore100()
    {
        var outcome = Evaluate(Abuse(0), [Check(SpamCop, ZoneAnswer.NotListed), Check(Psbl, ZoneAnswer.NotListed)], feodo: false)!;

        outcome.Reputation.ShouldBe(IpReputationRules.Clean);
        outcome.Score.ShouldBe(100);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["ip"].Text.ShouldBe("203.0.113.7");
        outcome.Evidence.Columns["country"].Text.ShouldBe("India");
        outcome.Evidence.Facets!["threats"].ShouldBe(["None"]);
        outcome.Rule.Note.ShouldBe("Not listed on any of 3 blacklists checked");
    }

    [Fact]
    public void AbuseReports_WithoutAListing_AreReported()
    {
        var outcome = Evaluate(Abuse(12), [Check(SpamCop, ZoneAnswer.NotListed)], feodo: false)!;

        outcome.Reputation.ShouldBe(IpReputationRules.Reported);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        outcome.Score.ShouldBe(88);
        Evaluate(Abuse(80), [], feodo: false)!.Rule.Severity.ShouldBe(FindingSeverity.Critical);
    }

    [Fact]
    public void Listings_DecideSeverity_AndLowerTheScore()
    {
        var sbl = Evaluate(Abuse(0), [new ListCheck(Spamhaus, Blocklists.Interpret(Spamhaus, Answer("127.0.0.2")))], feodo: false)!;
        sbl.Reputation.ShouldBe(IpReputationRules.Listed);
        sbl.Rule.Severity.ShouldBe(FindingSeverity.High);
        sbl.Score.ShouldBe(30);

        var twoLists = Evaluate(Abuse(0), [Listed(SpamCop), Listed(Psbl)], feodo: false)!;
        twoLists.Rule.Severity.ShouldBe(FindingSeverity.High);
        twoLists.Score.ShouldBe(50); // 40 for the worst list + 10 for the second
        twoLists.Evidence.Facets!["threats"].ShouldBe(["Spam"]);
        twoLists.Rule.Note.ShouldBe("Listed on 2 of 3 blacklists: SpamCop, PSBL");

        var botnet = Evaluate(Abuse(0), [], feodo: true)!;
        botnet.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        botnet.Score.ShouldBe(0);
    }

    [Fact]
    public void PolicyListing_IsNotABadSign()
    {
        var outcome = Evaluate(Abuse(0), [new ListCheck(Spamhaus, Blocklists.Interpret(Spamhaus, Answer("127.0.0.10")))], feodo: false)!;

        outcome.Reputation.ShouldBe(IpReputationRules.Clean);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Rule.Note.ShouldBe("Listed on 1 of 2 blacklists, low impact only: Spamhaus ZEN");
    }

    [Fact]
    public void PublicLists_AreTheWorkingOnes()
    {
        var zones = Blocklists.For(null).Select(l => l.Zone).ToList();

        zones.Count.ShouldBe(44);
        zones.ShouldBeUnique();
        zones.ShouldContain("b.barracudacentral.org");
        zones.ShouldContain("dnsbl.dronebl.org");
        // Closed, or refusing public resolvers: they would always look "not listed".
        zones.ShouldNotContain(z => z.EndsWith("sorbs.net", StringComparison.Ordinal) || z.EndsWith("spamrats.com", StringComparison.Ordinal));
        Blocklists.For("abcdefghijklmnopqrstuvwxyz").Count.ShouldBe(45);
    }

    [Fact]
    public void OnlyAListThatPassesItsTests_IsBelieved()
    {
        Blocklists.IsWorking(SpamCop, Answer("127.0.0.2"), NotFound).ShouldBeTrue();
        Blocklists.IsWorking(SpamCop, NotFound, NotFound).ShouldBeFalse(); // closed: never lists anything
        Blocklists.IsWorking(SpamCop, Answer("127.0.0.2"), Answer("127.0.0.2")).ShouldBeFalse(); // lists everything
        Blocklists.IsWorking(SpamCop, Answer("208.98.43.98"), Answer("208.98.40.35")).ShouldBeFalse(); // parked domain
        Blocklists.IsWorking(SpamCop, Answer("127.0.0.1"), NotFound).ShouldBeFalse(); // refuses the resolver
        Blocklists.IsWorking(SpamCop, DnsResponse.Failed, DnsResponse.Failed).ShouldBeFalse();

        // DroneBL's test entry answers 127.0.0.1; ImproWare has none, so its zone must exist.
        Blocklists.IsWorking(Named("DroneBL"), Answer("127.0.0.1"), NotFound).ShouldBeTrue();
        var zoneExists = new DnsResponse(DnsOutcome.NoError, []);
        Blocklists.IsWorking(Named("ImproWare Spam"), zoneExists, NotFound).ShouldBeTrue();
        Blocklists.IsWorking(Named("ImproWare Spam"), NotFound, NotFound).ShouldBeFalse();
        Blocklists.IsWorking(Named("ImproWare Spam"), DnsResponse.Failed, NotFound).ShouldBeFalse();
        Blocklists.IsWorking(Named("Suomispam"), Answer("127.0.0.99"), NotFound).ShouldBeTrue();
        Blocklists.IsWorking(Named("0spam"), Answer("127.0.0.2"), NotFound).ShouldBeTrue();
    }

    [Theory]
    [InlineData("SPFBL", "127.0.0.4", false)] // no mail server: GitHub, Microsoft …
    [InlineData("SPFBL", "127.0.0.5", false)]
    [InlineData("UCEPROTECT Level 2", "127.0.0.2", true)]
    [InlineData("UCEPROTECT Level 3", "127.0.0.2", true)] // whole provider: 8.8.8.8 is on it
    [InlineData("South Korean networks", "127.0.0.2", true)]
    [InlineData("JustSpam", "127.0.0.2", true)] // lists 1.1.1.1
    [InlineData("Pedantic", "127.0.0.2", true)] // lists Gmail's servers
    [InlineData("0spam", "127.0.0.1", true)]
    [InlineData("Tornevall", "127.0.0.16", false)]
    public void NetworkWideListings_AreShown_ButNeverCounted(string name, string code, bool shown)
    {
        var list = Named(name);

        var outcome = Evaluate(Abuse(0), [new ListCheck(list, Blocklists.Interpret(list, Answer(code)))], feodo: false)!;

        outcome.Reputation.ShouldBe(IpReputationRules.Clean);
        outcome.Score.ShouldBe(100);
        outcome.Evidence.Facets!["threats"].ShouldBe(["None"]);
        outcome.Evidence.Checks.ShouldNotContain(c => c.Tone == "bad");
        outcome.Evidence.Checks.Count(c => c.Name == name && c.Tone == "warn").ShouldBe(shown ? 1 : 0);
        outcome.Evidence.Checks.Single(c => c.Name == "Blacklist status").Status.ShouldBe(shown ? "Low impact only" : "Not listed");
        outcome.Rule.Note!.Contains(name, StringComparison.Ordinal).ShouldBe(shown);
    }

    [Theory]
    [InlineData("SPFBL", "127.0.0.2", "Bad reputation confirmed by complaints", "Spam")]
    [InlineData("Barracuda", "127.0.0.2", "Source of spam or unwanted traffic", "Spam")]
    [InlineData("SINGULARis", "127.0.0.3", "Source of spam or unwanted traffic", "Spam")]
    [InlineData("ImproWare Spam", "127.0.0.8", "Contacted a spam trap", "Spam")]
    [InlineData("DroneBL", "127.0.0.13", "Password guessing (brute force)", "Attacks")]
    [InlineData("DroneBL", "127.0.0.6", "Worm or spambot", "Malware")]
    [InlineData("Tornevall", "127.0.0.84", "Phishing, fraud or abuse of web forms", "Attacks")]
    [InlineData("Tornevall", "127.0.0.160", "Open proxy, Tor exit or anonymising service", "Attacks")]
    [InlineData("Abuse.ro", "127.0.0.3", "Abused or infected address", "Malware")]
    [InlineData("BlockedServers", "127.0.0.10", "Source of spam or port scans", "Spam")]
    [InlineData("Tor exit nodes", "127.0.0.100", "Tor exit node: anonymous traffic, attacks included, leaves from this address", "Attacks")]
    public void Listings_OfTheAddressItself_Count(string name, string code, string issue, string threat)
    {
        var list = Named(name);

        var outcome = Evaluate(Abuse(0), [Check(Psbl, ZoneAnswer.NotListed), new ListCheck(list, Blocklists.Interpret(list, Answer(code)))], feodo: false)!;

        outcome.Reputation.ShouldBe(IpReputationRules.Listed);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Medium);
        outcome.Rule.Note.ShouldBe($"Listed on 1 of 3 blacklists: {name}");
        outcome.Evidence.Facets!["threats"].ShouldBe([threat]);

        // Where it was detected, the issue, the proof and where to ask for removal.
        var detection = outcome.Evidence.Checks[2];
        detection.Name.ShouldBe(name);
        detection.Status.ShouldBe("Listed");
        detection.Lines.ShouldBe([$"Issue: {issue}", $"Type: {threat}"]);
        detection.Records.ShouldBe([$"7.113.0.203.{list.Zone} → {code}"]);
        detection.Recommendation.ShouldContain(list.RemovalUrl);
    }

    [Fact]
    public void AListThatCannotBeTested_IsBelievedOnlyWhenItListsTheAddress()
    {
        var list = Named("DNS Servicios");

        Blocklists.Interpret(list, NotFound).Answer.ShouldBe(ZoneAnswer.Unavailable); // not counted as checked
        Blocklists.Interpret(list, Answer("127.0.0.2")).Answer.ShouldBe(ZoneAnswer.Listed);
        Blocklists.IsWorking(list, DnsResponse.Failed, NotFound).ShouldBeTrue();
        Blocklists.IsWorking(list, DnsResponse.Failed, Answer("127.0.0.2")).ShouldBeFalse(); // lists everything
        Blocklists.IsWorking(list, DnsResponse.Failed, DnsResponse.Failed).ShouldBeFalse();
    }

    [Fact]
    public void TheListingCount_IsTheOneOtherCheckersShow()
    {
        var level3 = Named("UCEPROTECT Level 3");
        var outcome = Evaluate(Abuse(0), [Listed(SpamCop), new ListCheck(level3, Blocklists.Interpret(level3, Answer("127.0.0.2")))], feodo: false)!;

        outcome.Rule.Note.ShouldBe("Listed on 2 of 3 blacklists: SpamCop; low-impact: UCEPROTECT Level 3");
        outcome.Evidence.Checks[1].Lines.ShouldBe(["Listed on 2 of 3 blacklists checked", "Affecting the score: 1, low impact: 1"]);
        outcome.Score.ShouldBe(60); // the low-impact one costs nothing
    }

    [Fact]
    public void ManyCommunityLists_NeverLookLikeABotnet()
    {
        var lists = Blocklists.For(null).Where(l => l.Impact == ListImpact.Minor && l.Codes is null).Take(12).Select(Listed).ToArray();

        Evaluate(Abuse(0), lists, feodo: false)!.Score.ShouldBe(20); // 100 − 40 − at most 40 for further lists
    }

    [Fact]
    public void OnlyDetectingSources_AreNamed()
    {
        const string key = "abcdefghijklmnopqrstuvwxyz";
        var clean = Evaluate(Abuse(0), [.. Blocklists.For(key).Select(l => Check(l, ZoneAnswer.NotListed))], feodo: false)!;
        clean.Evidence.Checks.Select(c => c.Name).ShouldBe(["IP address", "Blacklist status", "Spam activity", "Attacks and abuse reports", "Malware and botnet"]);
        clean.Evidence.Checks.ShouldAllBe(c => c.Tone == "good" && c.Records.Count == 0);

        var listed = Evaluate(Abuse(64), [Check(Psbl, ZoneAnswer.NotListed), Listed(SpamCop), Listed(Spamhaus)], feodo: true)!;
        listed.Evidence.Checks.Select(c => c.Name).ShouldBe(["IP address", "Blacklist status", "abuse.ch Feodo Tracker", "Spamhaus ZEN", "SpamCop", "AbuseIPDB"]);
        System.Text.Json.JsonSerializer.Serialize(listed.Evidence).ShouldNotContain(key); // the DQS key stays secret
    }

    [Fact]
    public void TheAddress_ShowsItsHosts_AndHowTheScoreWasWorkedOut()
    {
        var facts = new IpReputationFacts(
            IPAddress.Parse("203.0.113.7"), Abuse(0), [Listed(SpamCop), Listed(Psbl)], false, null, "example.com", ["example.com", "mail.example.com"]);

        var outcome = IpReputationRules.Evaluate(facts)!;

        outcome.Evidence.Columns["score"].Text.ShouldBe("50");
        outcome.Evidence.Columns["where"].Text.ShouldBe("Listed on SpamCop, PSBL · example.com +1");
        var address = outcome.Evidence.Checks[0];
        address.Status.ShouldBe("Score 50/100");
        address.Lines.ShouldBe(["IP address: 203.0.113.7", "Found for: example.com", "Host names: example.com, mail.example.com", "Country: India"]);
        address.Recommendation.ShouldContain("100 − 40 (worst blacklist) − 10 (1 further blacklist) = 50.");
    }

    [Fact]
    public void AThreatNoSourceCouldCheck_SaysSo()
    {
        var outcome = Evaluate(AbuseLookup.NotConfigured, [Check(Psbl, ZoneAnswer.NotListed)], feodo: null)!;

        outcome.Evidence.Checks.Single(c => c.Name == "Spam activity").Status.ShouldBe("Clean");
        outcome.Evidence.Checks.Single(c => c.Name == "Attacks and abuse reports").Status.ShouldBe("Not checked");
        outcome.Evidence.Checks.Single(c => c.Name == "Malware and botnet").Status.ShouldBe("Not checked");
    }

    [Fact]
    public void NothingChecked_KeepsTheLastResult()
    {
        Evaluate(AbuseLookup.NotConfigured, [Check(SpamCop, ZoneAnswer.Unavailable)], feodo: null).ShouldBeNull();
        Evaluate(AbuseLookup.Limited, [], feodo: false).ShouldNotBeNull(); // the Feodo list was read
    }

    [Fact]
    public void IpReputation_IsTheRepuTracSubModule()
    {
        ScanModules.SubModulesOf(ScanModules.RepuTrac).ShouldBe([ScanModules.IpReputation, ScanModules.DomainReputation]);
        ScanModules.ReferencePrefix(ScanModules.IpReputation).ShouldBe("RT-IP");
        ScanModules.IdentifierTypes[ScanModules.RepuTrac].ShouldContain(ScanModules.IpAddressType);
    }

    private static readonly DnsResponse NotFound = new(DnsOutcome.NxDomain, []);

    private static DnsBlocklist Named(string name) => Blocklists.For(null).Single(l => l.Name == name);

    private static IpReputationOutcome? Evaluate(AbuseLookup abuse, ListCheck[] lists, bool? feodo) =>
        IpReputationRules.Evaluate(new IpReputationFacts(IPAddress.Parse("203.0.113.7"), abuse, lists, feodo, null));

    private static AbuseLookup Abuse(int score) =>
        new(AbuseLookupStatus.Found, new AbuseReport(score, "IN", score > 0 ? 5 : 0, score > 0 ? 3 : 0, null, null, null, false));

    private static ListCheck Check(DnsBlocklist list, ZoneAnswer answer) =>
        new(list, answer == ZoneAnswer.NotListed ? BlocklistResult.NotListed : BlocklistResult.Unavailable);

    private static ListCheck Listed(DnsBlocklist list) => new(list, Blocklists.Interpret(list, Answer("127.0.0.2")));

    private static DnsResponse Answer(params string[] codes) =>
        new(DnsOutcome.NoError, [.. codes.Select(c => new DnsAnswer("5.113.0.203.zone.test", DnsRecordType.A, c))]);
}
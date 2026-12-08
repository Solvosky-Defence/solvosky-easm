using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.MailShield;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.EmailSpoofing;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.MailSecurity;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.UnitTests.Modules.MailShield;

/// <summary>Email Security: SPF / DMARC / MTA-STS / BIMI parsing, the result rules and the table columns.</summary>
public sealed class EmailSecurityChecksTests
{
    private static TextLookupFn Dns(Dictionary<string, string[]> zone) => (name, _) =>
        Task.FromResult(zone.TryGetValue(name, out var records)
            ? new TextLookup(RecordLookupKind.Found, records, [])
            : TextLookup.NoRecord);

    [Theory]
    [InlineData("v=DMARC1; p=reject; rua=mailto:d@example.com", "Reject", true)]
    [InlineData("v=DMARC1; p=quarantine; pct=50", "Quarantine (50%)", false)]
    [InlineData("v=DMARC1; p=none", "None", false)]
    [InlineData("v=DMARC1; p=reject; sp=none", "Reject", false)]
    [InlineData("v=DMARC1; rua=mailto:x@example.com", "Invalid", false)]
    public void Dmarc_PolicyLabelAndEnforcement(string record, string status, bool enforces)
    {
        var result = DmarcCheck.Evaluate(record);
        result.Status.ShouldBe(status);
        result.Enforces.ShouldBe(enforces);
    }

    [Fact]
    public async Task Spf_FollowsIncludes_AndReadsTheAllPolicy()
    {
        var zone = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["example.com"] = ["v=spf1 include:_spf.mail.test mx -all", "google-site-verification=abc"],
            ["_spf.mail.test"] = ["v=spf1 ip4:192.0.2.0/24 include:_net.mail.test ~all"],
            ["_net.mail.test"] = ["v=spf1 a -all"],
        };

        var result = await SpfCheck.RunAsync("example.com", Dns(zone), default);

        result.Status.ShouldBe("Hard fail");
        result.Enforces.ShouldBeTrue();
        result.Lookups.ShouldBe(4); // include, mx, include, a
    }

    [Fact]
    public async Task Spf_MissingOrDuplicated_IsReported()
    {
        (await SpfCheck.RunAsync("example.com", Dns(new(StringComparer.Ordinal)), default)).Status.ShouldBe("Missing");
        var twice = new Dictionary<string, string[]>(StringComparer.Ordinal) { ["example.com"] = ["v=spf1 -all", "v=spf1 ~all"] };
        (await SpfCheck.RunAsync("example.com", Dns(twice), default)).Status.ShouldBe("Multiple records");
    }

    [Fact]
    public async Task EmailSpoofing_WithoutDmarc_IsSpoofable_AndCritical_WhenSpfIsMissingToo()
    {
        var lookup = Dns(new(StringComparer.Ordinal));
        var outcome = EmailSpoofingRules.Evaluate(
            "example.com",
            await SpfCheck.RunAsync("example.com", lookup, default),
            await DmarcCheck.RunAsync("example.com", lookup, default),
            await DkimCheck.RunAsync("example.com", lookup, default));

        outcome.Evidence.Summary.ShouldBe("Spoofable");
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        outcome.Evidence.Columns["dmarc"].Text.ShouldBe("Missing");
        outcome.Evidence.Checks.Select(c => c.Name).ShouldBe(["DMARC", "SPF", "DKIM"]);
        outcome.Unverified.ShouldBeFalse();
    }

    [Fact]
    public async Task Dmarc_SubdomainWithoutItsOwnRecord_IsProtectedByItsParent()
    {
        var zone = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["_dmarc.example.com"] = ["v=DMARC1; p=none; sp=reject; rua=mailto:d@example.com"],
        };

        var result = await DmarcCheck.RunAsync("mail.shop.example.com", Dns(zone), default);

        result.Status.ShouldBe("Reject");
        result.Enforces.ShouldBeTrue();
        result.PolicySource.ShouldBe("example.com");

        // No sp=: the parent's p= applies; its own record always wins.
        zone["_dmarc.example.com"] = ["v=DMARC1; p=quarantine"];
        (await DmarcCheck.RunAsync("shop.example.com", Dns(zone), default)).Status.ShouldBe("Quarantine");
        zone["_dmarc.shop.example.com"] = ["v=DMARC1; p=none"];
        var own = await DmarcCheck.RunAsync("shop.example.com", Dns(zone), default);
        own.Status.ShouldBe("None");
        own.PolicySource.ShouldBeNull();

        DmarcCheck.Parents("a.b.example.com").ShouldBe(["b.example.com", "example.com"]);
        DmarcCheck.Parents("example.com").ShouldBeEmpty();
    }

    [Fact]
    public async Task Spf_RedirectInsideAnInclude_DoesNotDecideTheDomainPolicy()
    {
        var zone = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["example.com"] = ["v=spf1 include:_spf.provider.test"],
            ["_spf.provider.test"] = ["v=spf1 redirect=_spf2.provider.test"],
            ["_spf2.provider.test"] = ["v=spf1 ip4:192.0.2.0/24 -all"],
        };

        (await SpfCheck.RunAsync("example.com", Dns(zone), default)).Status.ShouldBe("No all mechanism");

        zone["example.com"] = ["v=spf1 redirect=_spf.provider.test"];
        (await SpfCheck.RunAsync("example.com", Dns(zone), default)).Status.ShouldBe("Hard fail");
    }

    [Fact]
    public void MtaSts_PolicyIsParsed_AndWildcardsCoverOneLabel()
    {
        var policy = MtaStsPolicy.Parse("version: STSv1\r\nmode: enforce\r\nmx: *.mail.protection.outlook.com\r\nmx: mx1.example.com\r\nmax_age: 604800\r\n");

        policy.Valid.ShouldBeTrue();
        policy.Mode.ShouldBe("enforce");
        policy.Covers("example-com.mail.protection.outlook.com.").ShouldBeTrue();
        policy.Covers("a.b.mail.protection.outlook.com").ShouldBeFalse();
        policy.Covers("MX1.example.com").ShouldBeTrue();
        policy.Covers("mx2.example.com").ShouldBeFalse();
        MtaStsPolicy.Parse("version: STSv1\nmode: enforce\nmax_age: 10").Valid.ShouldBeFalse(); // enforce needs mx
    }

    [Fact]
    public void MailSecurity_StartTlsNotOffered_IsHigh_AndMissingPoliciesAreIssues()
    {
        var facts = new MailSecurityFacts(
            new MxLookup(RecordLookupKind.Found, [new MxHost("mx.example.com", 10)]),
            TextLookup.NoRecord,
            [],
            null,
            null,
            TextLookup.NoRecord,
            [new StartTlsResult("mx.example.com", "Not offered", Tone.Bad, "no STARTTLS")],
            true);

        var outcome = MailSecurityRules.Evaluate("example.com", facts);

        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Summary.ShouldBe("Unencrypted delivery");
        outcome.Evidence.Columns["mtaSts"].Text.ShouldBe("None");
        outcome.Evidence.Columns["issue"].Text.ShouldBe("STARTTLS · Not offered +2 issues");
    }

    [Fact]
    public void MailSecurity_NullMx_MeansNoInboundMail()
    {
        var facts = new MailSecurityFacts(
            new MxLookup(RecordLookupKind.Found, [new MxHost(DohParser.NullMx, 0)]),
            TextLookup.NoRecord, [], null, null, TextLookup.NoRecord, [], true);

        var outcome = MailSecurityRules.Evaluate("example.com", facts);

        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["mx"].Text.ShouldBe("Null MX");
    }

    [Fact]
    public void BimiLogo_MustBeSvgTinyPs_WithoutScript()
    {
        static byte[] Svg(string s) => System.Text.Encoding.UTF8.GetBytes(s);

        BimiChecks.CheckLogo(Svg("<svg version=\"1.2\" baseProfile=\"tiny-ps\"><title>Brand</title></svg>")).Status.ShouldBe("Valid");
        BimiChecks.CheckLogo(Svg("<svg><title>Brand</title></svg>")).Status.ShouldBe("Not Tiny PS");
        BimiChecks.CheckLogo(Svg("<svg baseProfile=\"tiny-ps\"><title>x</title><script>alert(1)</script></svg>")).Status.ShouldBe("Not Tiny PS");
        BimiChecks.CheckLogo(Svg("<html></html>")).Status.ShouldBe("Not SVG");
        BimiChecks.CheckCertificate(Svg("not a certificate"), DateTimeOffset.UtcNow).Status.ShouldBe("Invalid");
    }

    [Fact]
    public void Columns_AreReadFromTheEvidence_WithTheirTone()
    {
        var row = new FindingRawRow(
            Guid.NewGuid(), "ES-SP-2612-0001", "mailshield", "email-spoofing", FindingSeverity.High, FindingStatus.Open,
            "example.com", "DMARC none", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, 0, "example.com",
            AssetState.Active, [], null, null, null, null)
        {
            Evidence = """{"summary":"Spoofable","grade":"D","columns":{"spf":{"text":"Hard fail","tone":"good"},"dmarc":{"text":"None","tone":"<script>"}},"checks":[]}""",
        };
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);

        EmailSpoofingColumns.Fill(data, row);

        data["spf"].ShouldBe("Hard fail");
        data["spfTone"].ShouldBe("good");
        data["dmarcTone"].ShouldBe("neutral"); // unknown tones are never passed on
        data["summary"].ShouldBe("Spoofable");
        data["spoofStatus"].ShouldBe("Spoofable"); // older evidence without the column: taken from the summary
        data["spoofStatusTone"].ShouldBe("bad");
        EvidenceColumns.Summary("not json").ShouldBe("Not scanned");
    }
}
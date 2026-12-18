using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.BrandGuard;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;
using SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.BrandGuard;

/// <summary>Brand Defense › Domain Impersonation: look-alike names, similarity, the website check and the risk rules.</summary>
public sealed class DomainImpersonationTests
{
    private static readonly DomainParts Varachha = new("varachha", "bank.in");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("onlinesbi.sbi.bank.in", "sbi", "bank.in")]
    [InlineData("varachha.bank.in", "varachha", "bank.in")]
    [InlineData("www.example.co.uk", "example", "co.uk")]
    [InlineData("shop.example.com", "example", "com")]
    [InlineData("Example.COM.", "example", "com")]
    public void RegistrableDomain_IsTheLabelBeforeThePublicSuffix(string host, string label, string suffix) =>
        DomainSuffixes.Registrable(host).ShouldBe(new DomainParts(label, suffix));

    [Theory]
    [InlineData("bank.in")]
    [InlineData("com")]
    [InlineData("")]
    public void BareSuffixes_HaveNoRegistrableDomain(string host) => DomainSuffixes.Registrable(host).ShouldBeNull();

    [Fact]
    public void Generator_MakesTheKnownKindsOfLookalikes()
    {
        var candidates = LookalikeGenerator.Generate(Varachha, 10_000);
        var byName = candidates.ToDictionary(c => c.Domain, c => c.Technique);

        byName["varachha.com"].ShouldBe(LookalikeGenerator.TldSwap);
        byName["varchha.bank.in"].ShouldBe(LookalikeGenerator.Omission);
        byName["vaarchha.bank.in"].ShouldBe(LookalikeGenerator.Transposition);
        byName["varachhaa.bank.in"].ShouldBe(LookalikeGenerator.Repetition);
        byName["varachha-login.bank.in"].ShouldBe(LookalikeGenerator.Combo);
        byName["securevarachha.com"].ShouldBe(LookalikeGenerator.Combo);
        byName["varachhabank.in"].ShouldBe(LookalikeGenerator.JoinedSuffix);
        byName["varachha-bank.com"].ShouldBe(LookalikeGenerator.JoinedSuffix);
        byName["var-achha.bank.in"].ShouldBe(LookalikeGenerator.Hyphenation);
        candidates.ShouldContain(c => c.Technique == LookalikeGenerator.UnicodeHomoglyph && c.Domain.StartsWith("xn--", StringComparison.Ordinal));
    }

    [Fact]
    public void Generator_NeverReturnsTheOriginalOrAnInvalidNameAndKeepsTheCap()
    {
        var candidates = LookalikeGenerator.Generate(Varachha, 10_000);

        candidates.ShouldNotContain(c => c.Domain == "varachha.bank.in");
        candidates.ShouldAllBe(c => LookalikeGenerator.IsValidName(c.Domain));
        candidates.Select(c => c.Domain).Distinct().Count().ShouldBe(candidates.Count);
        LookalikeGenerator.Generate(Varachha, 120).Count.ShouldBe(120);
        LookalikeGenerator.Generate(Varachha, 120)[0].Technique.ShouldBe(LookalikeGenerator.TldSwap);
    }

    [Fact]
    public void UnicodeLookalikes_AreShownInUnicodeAndCheckedAsPunycode()
    {
        var cyrillic = LookalikeGenerator.Generate(Varachha, 10_000).First(c => c.Display == "vаrachha.bank.in"); // Cyrillic а

        cyrillic.Domain.ShouldStartWith("xn--");
        LookalikeGenerator.ToUnicode(cyrillic.Domain).ShouldBe("vаrachha.bank.in");
    }

    [Theory]
    [InlineData("varachha.bank.in", 100)]
    [InlineData("varachha.com", 94)]
    [InlineData("varchha.bank.in", 88)]
    [InlineData("vaarchha.bank.in", 88)]
    public void Similarity_ScoresHowANameReads(string candidate, int expected) =>
        LookalikeSimilarity.Score(Varachha, candidate).ShouldBe(expected);

    [Fact]
    public void Similarity_ReadsLookalikeLettersAsTheLetterTheyImitate()
    {
        var cyrillic = LookalikeGenerator.Generate(Varachha, 10_000).First(c => c.Display == "vаrachha.bank.in");

        LookalikeSimilarity.Score(Varachha, cyrillic.Domain).ShouldBe(99);
        LookalikeSimilarity.Score(new DomainParts("microsoft", "com"), "rnicrosoft.com").ShouldBe(99);
        LookalikeSimilarity.Score(new DomainParts("google", "com"), "g00gle.com").ShouldBe(99);
    }

    [Fact]
    public void Similarity_KeepsBrandPlusWordHighAndUnrelatedNamesLow()
    {
        LookalikeSimilarity.Score(Varachha, "varachha-login.bank.in").ShouldBeGreaterThan(75);
        LookalikeSimilarity.Score(Varachha, "netbanking.bank.in").ShouldBeLessThan(40);
    }

    [Fact]
    public void Site_ParkingPagesAreParkedEvenWhenTheyNameTheLookalike()
    {
        var site = Classify(Page(200, "<title>varachha-login.com is for sale</title>This domain is for sale! Make an offer on varachha-login.com"), "varachha-login.com");

        site.Kind.ShouldBe(SiteKind.Parked);
        site.Title.ShouldBe("varachha-login.com is for sale");
    }

    [Fact]
    public void Site_LoginFormAboutTheBrandIsALoginPage()
    {
        var site = Classify(Page(200, "<title>Varachha Bank – Sign in</title><form><input type=\"password\" name=\"p\"></form>"), "varachha-secure.com");

        site.Kind.ShouldBe(SiteKind.LoginPage);
        site.LoginForm.ShouldBeTrue();
        site.BrandHits.ShouldContain("mentions \"varachha\"");
    }

    [Fact]
    public void Site_LinksToTheRealSiteCountAsBrandContent() =>
        Classify(Page(200, "<a href=\"https://varachha.bank.in/help\">Help</a>"), "varachha-help.com").Kind.ShouldBe(SiteKind.BrandContent);

    [Theory]
    [InlineData("https://varachha.bank.in/", true)]
    [InlineData("https://www.varachha.bank.in/login", true)]
    [InlineData("https://elsewhere.example/", false)]
    public void Site_RedirectsAreToTheCustomerOrElsewhere(string location, bool toCustomer) =>
        Classify(Page(301, string.Empty, location), "varachha.com").Kind.ShouldBe(toCustomer ? SiteKind.RedirectToYou : SiteKind.Redirect);

    [Fact]
    public void Site_TheBrandInsideAnotherWordIsNotTheBrand()
    {
        var vsbank = new DomainParts("vsbank", "in");
        var page = Page(200, "<title>BVS Bank</title>Welcome to bvsbank online <form><input type=password></form>");

        SiteClassifier.Classify(page, "bvsbank.com", "bvsbank.com", vsbank, "vsbank.in", []).Kind.ShouldBe(SiteKind.Live);
    }

    [Fact]
    public void Site_TheSameNameUnderAnotherTldNamingItselfIsOnlyLive()
    {
        var vsbank = new DomainParts("vsbank", "in");
        var page = Page(200, "<title>VSBank</title><h1>vsbank</h1>");

        SiteClassifier.Classify(page, "vsbank.xyz", "vsbank.xyz", vsbank, "vsbank.in", []).Kind.ShouldBe(SiteKind.Live);
        SiteClassifier.Classify(Page(200, "<a href=\"https://vsbank.in/\">vsbank</a>"), "vsbank.xyz", "vsbank.xyz", vsbank, "vsbank.in", [])
            .Kind.ShouldBe(SiteKind.BrandContent);
    }

    [Fact]
    public void Site_ExpiredDomainPagesAreParked() =>
        Classify(Page(200, "<title>Your domain is expired</title>"), "hcfc.in").Kind.ShouldBe(SiteKind.Parked);

    [Fact]
    public void Rules_NoWebsiteIsARedSiteSymbolWithShortCardResults()
    {
        var outcome = ImpersonationRules.Evaluate(Facts(registration: new RegistrationCheck(WhoisOutcome.Found, Whois(Now.AddDays(-400)))));

        outcome.Evidence.Columns["site"].ShouldBe(new CellValue("No", "bad"));
        outcome.Evidence.Checks.Select(c => c.Status).ShouldBe(["94% similar", "Resolves", "No MX record", "Registered", "No website"]);
    }

    [Fact]
    public void Site_ExpiredDomainNameServersAreParked() =>
        SiteClassifier.Classify(Page(200, "<title>x</title>"), "vsbank.xyz", "vsbank.xyz", new DomainParts("vsbank", "in"), "vsbank.in",
            ["dns1.onamae-expireddomain.com"]).Kind.ShouldBe(SiteKind.Parked);

    [Fact]
    public void Rules_ALookalikeOnTheCustomersOwnServerIsProbablyTheirs()
    {
        var outcome = ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.Live)) with { CustomerAddresses = ["203.0.113.10"] });

        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Rule.Note.ShouldContain("203.0.113.10");
        ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.Live)) with { Addresses = ["104.21.59.216"], CustomerAddresses = ["104.21.59.216"] })
            .Rule.Severity.ShouldBe(FindingSeverity.Medium); // a Cloudflare edge address is shared by everyone
    }

    [Fact]
    public void Site_NoAnswerIsUnreachable() =>
        Classify(PageResult.Failed("timeout"), "varachha.com").Kind.ShouldBe(SiteKind.Unreachable);

    [Theory] // pages seen in a live scan: the server answered with an error code, yet a browser shows a site
    [InlineData(403, "<title>Just a moment...</title>")] // Cloudflare bot check
    [InlineData(403, "<title>Attention Required! | Cloudflare</title>")]
    [InlineData(403, "<title>403 Forbidden</title>")]
    [InlineData(401, "")]
    [InlineData(503, "<title>Just a moment...</title>")]
    [InlineData(410, "<title>体育直播导航 · 绿茵赛场</title>")] // besbl.com: a real page sent as 410
    [InlineData(200, "<title>Grupa Pino</title>")]
    public void Site_ErrorCodeFromARealSiteIsAWebsite(int status, string html)
    {
        var site = Classify(Page(status, html), "lookalike.example");

        site.Kind.ShouldBe(SiteKind.Live);
        ImpersonationRules.Evaluate(Facts(site: site)).Evidence.Columns["site"].ShouldBe(new CellValue("Yes", "good"));
    }

    [Theory] // no working site: server errors, bare "not found" and hosting "not connected" pages
    [InlineData(404, "<title>Not Found</title>")]
    [InlineData(404, "")]
    [InlineData(404, "<title>ConnectYourDomain Error | Wix.com</title>")]
    [InlineData(404, "<title>This app isn't live yet</title>")]
    [InlineData(404, "<title>Dead End</title>")]
    [InlineData(402, "<title>Store unavailable</title>")]
    [InlineData(521, "<title>bxsbl.com | 521: Web server is down</title>")]
    [InlineData(503, "")]
    [InlineData(500, "<title>Welcome</title>")]
    public void Site_ServerErrorOrNotConnectedPageIsNoWebsite(int status, string html) =>
        Classify(Page(status, html), "lookalike.example").Kind.ShouldBe(SiteKind.Unreachable);

    [Fact]
    public void Site_InvalidCertificateIsShownInTheWebsiteCard()
    {
        var page = Page(200, "<title>Grupa Pino</title>") with { CertificateProblem = "not trusted (self-signed, expired or unknown issuer)" };
        var site = Classify(page, "lookalike.example");

        site.Kind.ShouldBe(SiteKind.Live);
        ImpersonationRules.Evaluate(Facts(site: site)).Evidence.Checks.Single(c => c.Name == "Website").Lines
            .ShouldContain("Certificate: not trusted (self-signed, expired or unknown issuer) (browsers show a warning)");
    }

    [Fact]
    public void Rules_PhishingListAndLoginPagesAreCritical()
    {
        ImpersonationRules.Evaluate(Facts(phishing: "varachha-kyc.com")).Rule.Severity.ShouldBe(FindingSeverity.Critical);
        ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.LoginPage))).Rule.Severity.ShouldBe(FindingSeverity.Critical);
    }

    [Fact]
    public void Rules_AVerySimilarNameThatCanSendMailIsHigh()
    {
        var outcome = ImpersonationRules.Evaluate(Facts(similarity: 92, mx: new MxLookup(RecordLookupKind.Found, [new MxHost("mx.evil.example", 10)])));

        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Columns["mx"].ShouldBe(new CellValue("Yes", "good"));
        outcome.Evidence.Facets!["mx"].ShouldBe(["Yes"]);
    }

    [Fact]
    public void Rules_NewRegistrationWithALiveSiteIsHigh()
    {
        var registration = new RegistrationCheck(WhoisOutcome.Found, Whois(Now.AddDays(-5)));
        var outcome = ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.Live), registration: registration));

        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Columns["registrar"].Tone.ShouldBe("bad");
        outcome.Evidence.Columns["registered"].Text.ShouldBe("2026-12-12");
        outcome.Evidence.Facets!["age"].ShouldBe(["New (<30 days)"]);
    }

    [Fact]
    public void Rules_TheCustomersOwnDefensiveRegistrationsAreLow()
    {
        ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.RedirectToYou))).Rule.Severity.ShouldBe(FindingSeverity.Low);
        ImpersonationRules.Evaluate(Facts(nameServers: ["ns1.varachha.bank.in", "ns2.varachha.bank.in"], similarity: 95,
            mx: new MxLookup(RecordLookupKind.Found, [new MxHost("mx.varachha.bank.in", 10)]))).Rule.Severity.ShouldBe(FindingSeverity.Low);
    }

    [Fact]
    public void Rules_ParkedNamesAreLowAndTheSymbolsSayWhatWasFound()
    {
        var outcome = ImpersonationRules.Evaluate(Facts(site: Site(SiteKind.Parked)));

        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["mx"].ShouldBe(new CellValue("No", "bad"));
        outcome.Evidence.Columns["site"].ShouldBe(new CellValue("Yes", "good"));
        outcome.Evidence.Checks.Single(c => c.Name == "Website").Status.ShouldBe("Parked");
        outcome.Evidence.Columns["lookalike"].Text.ShouldBe("varachha.com");
        outcome.Evidence.Checks.Select(c => c.Name).ShouldBe(["Look-alike", "DNS", "Mail (MX)", "Registration", "Website"]);
    }

    private static SiteCheck Classify(PageResult page, string lookalike) =>
        SiteClassifier.Classify(page, lookalike, lookalike, Varachha, "varachha.bank.in", []);

    private static PageResult Page(int status, string html, string? redirect = null) =>
        new(new Uri("https://lookalike.example/"), status, new Dictionary<string, string>(StringComparer.Ordinal), [], html, redirect, null, null);

    private static SiteCheck Site(SiteKind kind) => SiteCheck.NoWebsite with { Kind = kind, Status = 200 };

    private static WhoisSnapshot Whois(DateTimeOffset registered) =>
        new(WhoisSource.Rdap, "rdap.example", "Example Registrar", "9999", registered, registered, registered.AddYears(1), ["active"], ["ns1.host.example"], true, false);

    [Fact]
    public void Rules_LocationIsTheHostingCountryCodeWithItsNameForTheTooltip()
    {
        var outcome = ImpersonationRules.Evaluate(Facts() with { Country = new HostCountry("IN", "India") });

        outcome.Evidence.Columns["ip"].Text.ShouldBe("203.0.113.10");
        outcome.Evidence.Columns["location"].Text.ShouldBe("IN");
        outcome.Evidence.Columns["country"].Text.ShouldBe("India");
        ImpersonationRules.Evaluate(Facts()).Evidence.Columns.ShouldNotContainKey("location");
    }

    [Theory] // rows scanned before the country was looked up get it from the stored IP locations
    [InlineData(null)]
    [InlineData("Mumbai, India · AS18229")] // the old free-text location
    public void Columns_LocationFallsBackToTheStoredCountryOfTheIp(string? storedLocation)
    {
        var location = storedLocation is null ? string.Empty : $", \"location\": {{\"text\": \"{storedLocation}\", \"tone\": \"neutral\"}}";
        var evidence = $"{{\"columns\": {{\"ip\": {{\"text\": \"162.255.119.27, 1.1.1.1\", \"tone\": \"neutral\"}}{location}}}}}";
        var row = new FindingRawRow(
            Guid.NewGuid(), "BD-DI-2612-0001", "brandguard", "domain-impersonation", FindingSeverity.High, FindingStatus.Open,
            "vbsbl.com", null, Now, Now, 0, "bsbl.bank.in", AssetState.Active, [], null, null, null, null)
        { Evidence = evidence, CountryCode = "us", CountryName = "United States" };
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);

        DomainImpersonationColumns.Fill(data, row);

        data["location"].ShouldBe("US");
        data["country"].ShouldBe("United States");
        DomainImpersonationColumns.FirstAddress(EvidenceColumns.ColumnText(evidence, "ip")).ShouldBe("162.255.119.27");
    }

    [Fact]
    public void Columns_AScannedCountryCodeIsKept()
    {
        var row = new FindingRawRow(
            Guid.NewGuid(), "BD-DI-2612-0001", "brandguard", "domain-impersonation", FindingSeverity.High, FindingStatus.Open,
            "vbsbl.com", null, Now, Now, 0, "bsbl.bank.in", AssetState.Active, [], null, null, null, null)
        {
            Evidence = "{\"columns\": {\"location\": {\"text\": \"IN\", \"tone\": \"neutral\"}, \"country\": {\"text\": \"India\", \"tone\": \"neutral\"}}}",
            CountryCode = "US",
        };
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);

        DomainImpersonationColumns.Fill(data, row);

        data["location"].ShouldBe("IN");
        data["country"].ShouldBe("India");
    }

    private static LookalikeFacts Facts(
        int similarity = 94,
        MxLookup? mx = null,
        SiteCheck? site = null,
        RegistrationCheck? registration = null,
        string? phishing = null,
        IReadOnlyList<string>? nameServers = null) =>
        new(
            new LookalikeCandidate("varachha.com", "varachha.com", LookalikeGenerator.TldSwap),
            Varachha,
            "varachha.bank.in",
            similarity,
            ["203.0.113.10"],
            nameServers ?? ["ns1.host.example"],
            mx ?? MxLookup.NoRecord,
            registration ?? RegistrationCheck.NotChecked,
            site ?? SiteCheck.NoWebsite,
            phishing,
            true,
            null,
            Now);
}
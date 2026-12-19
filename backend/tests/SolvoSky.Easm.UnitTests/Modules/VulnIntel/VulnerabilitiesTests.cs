using System.Text;

using SolvoSky.Easm.Application.Modules.VulnIntel;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

namespace SolvoSky.Easm.UnitTests.Modules.VulnIntel;

/// <summary>VulnIntel › Vulnerabilities: reading software versions, NVD data, version matching, severity and the result.</summary>
public sealed class VulnerabilitiesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
    private static readonly SoftwareProduct Apache = SoftwareCatalog.Find("apache")!;
    private static readonly SoftwareProduct Nginx = SoftwareCatalog.Find("nginx")!;
    private static readonly SoftwareProduct OpenSsh = SoftwareCatalog.Find("openssh")!;
    private static readonly SoftwareProduct Php = SoftwareCatalog.Find("php")!;

    [Theory]
    [InlineData("2.4.9", "2.4.10", -1)]
    [InlineData("2.4", "2.4.0", 0)]
    [InlineData("1.1.1", "1.1.1w", -1)]
    [InlineData("1.0.2k", "1.0.2za", -1)]
    [InlineData("9.0.0-M1", "9.0.0", -1)]
    [InlineData("2.0-rc1", "2.0-beta2", 1)]
    [InlineData("8.9", "8.9p1", -1)]
    [InlineData("10.0", "9.9p2", 1)]
    public void Versions_AreComparedLikeVendorsWriteThem(string a, string b, int expected)
    {
        Math.Sign(SoftwareVersion.Compare(a, b)).ShouldBe(expected);
        Math.Sign(SoftwareVersion.Compare(b, a)).ShouldBe(-expected);
    }

    [Fact]
    public void Software_IsReadFromTechnologiesAndGreetings()
    {
        Text(SoftwareCatalog.FromTechnology("Nginx 1.18.0")).ShouldBe("nginx 1.18.0");
        Text(SoftwareCatalog.FromTechnology("Apache HTTP Server 2.4.49")).ShouldBe("apache 2.4.49");
        Text(SoftwareCatalog.FromTechnology("Nginx")).ShouldBe("nginx hidden");
        Text(SoftwareCatalog.FromTechnology("PHP 8")).ShouldBe("php hidden"); // not one release
        Text(SoftwareCatalog.FromTechnology("jQuery 1.12.4")).ShouldBe("unknown"); // Library Scanner

        Text(SoftwareCatalog.FromGreeting("SSH-2.0-OpenSSH_8.9p1 Ubuntu-3ubuntu0.6")).ShouldBe("openssh 8.9p1");
        Text(SoftwareCatalog.FromGreeting("MySQL 8.0.36-0ubuntu0.22.04.1")).ShouldBe("mysql 8.0.36");
        Text(SoftwareCatalog.FromGreeting("MySQL 5.5.5-10.6.12-MariaDB-log")).ShouldBe("mariadb 10.6.12");
        Text(SoftwareCatalog.FromGreeting("220 ProFTPD 1.3.5e Server ready.")).ShouldBe("proftpd 1.3.5e");
        Text(SoftwareCatalog.FromGreeting("220 mail.example.com ESMTP Postfix")).ShouldBe("unknown");

        SoftwareCatalog.Distribution("SSH-2.0-OpenSSH_8.9p1 Ubuntu-3ubuntu0.6").ShouldBe("Ubuntu");
        SoftwareCatalog.Distribution("Server: nginx/1.18.0").ShouldBeNull();
        SoftwareCatalog.Windows("Server: Apache/2.4.49 (Win64) PHP/8.0.1").ShouldBe(true);
        SoftwareCatalog.Windows("Server: Apache/2.4.49 (Unix)").ShouldBe(false);
        SoftwareCatalog.Windows("Server: Apache/2.4.49").ShouldBeNull();
    }

    [Fact]
    public void TechStackAndOpenPortEvidence_AreRead()
    {
        const string tech = """
            {"checks":[{"name":"Web response","status":"HTTP 200","lines":["Checked https://www.example.com/","Server: nginx/1.18.0 (Ubuntu)"],"records":[]},
             {"name":"Nginx 1.18.0","lines":["Category: Web server","Found in: Server header"],"records":["Server: nginx/1.18.0 (Ubuntu)"]},
             {"name":"PHP","lines":["Category: Programming language","Found in: cookie name"],"records":[]},
             {"name":"jQuery 1.12.4","lines":[],"records":[]}]}
            """;
        var web = SoftwareInventory.FromTechStack(tech, "www.example.com", Now);
        var nginx = web.Single(s => s.Product == Nginx);
        nginx.Sighting!.Version.ShouldBe("1.18.0");
        nginx.Sighting.FoundIn.ShouldBe("Server header");
        nginx.Sighting.Proof.ShouldBe("Server: nginx/1.18.0 (Ubuntu)");
        nginx.Distribution.ShouldBe("Ubuntu");
        web.Single(s => s.Product == Php).Sighting!.Version.ShouldBeEmpty();
        web.ShouldContain(s => s.Product == null && s.Distribution == "Ubuntu");

        const string port = """{"detail":{"ip":"203.0.113.7","port":22,"banner":"SSH-2.0-OpenSSH_8.9p1 Ubuntu-3ubuntu0.6","hosts":["a.example.com"]}}""";
        var ssh = SoftwareInventory.FromOpenPort(port, "203.0.113.7", Now).Single();
        ssh.Product.ShouldBe(OpenSsh);
        ssh.Sighting!.Port.ShouldBe(22);
        ssh.Sighting.Host.ShouldBe("a.example.com");

        SoftwareInventory.FromTechStack("not json", "x", Now).ShouldBeEmpty();
        SoftwareInventory.FromOpenPort(null, "x", Now).ShouldBeEmpty();
    }

    [Fact]
    public void NvdAnswer_KeepsTheVersionsOfTheProduct()
    {
        var (total, cves) = NvdParser.Parse(Encoding.UTF8.GetBytes(NvdAnswer), Apache);

        total.ShouldBe(4);
        cves.Select(c => c.Id).ShouldBe(["CVE-2021-41773", "CVE-2024-40898", "CVE-2026-0001"]); // the rejected one is left out
        var known = cves[0];
        known.Cvss!.Score.ShouldBe(9.8);
        known.Cvss.AttackVector.ShouldBe("Network");
        known.KnownExploit!.AddedOn.ShouldBe("2021-11-03");
        known.Exploitation.ShouldBe("active");
        known.Weaknesses.ShouldBe(["CWE-22"]);
        known.ExploitLinks.ShouldBe(["https://example.org/exploit"]); // http links are not shown
        known.Ssvc.ShouldBe(new SsvcRating("active", "yes", null));
        known.References!.Select(r => r.Url).ShouldBe(["https://example.org/exploit"]);
        known.References![0].Tags.ShouldBe(["Exploit"]);
        known.LastModified.HasValue.ShouldBeFalse();
        cves[1].Ssvc.ShouldBeNull();
        known.VendorData.ShouldBeFalse();

        var windows = cves[1].Affected.Single();
        windows.Condition.ShouldBe("Microsoft Windows");
        windows.Platform.ShouldBe("windows");

        var vendor = cves[2];
        vendor.VendorData.ShouldBeTrue();
        vendor.Affected.ShouldBe([new AffectedRange(null, "2.4.0", true, "2.4.70", null)]);
    }

    [Fact]
    public void VendorVersions_AreRead()
    {
        NvdParser.VendorRange("8.1.*", "8.1.29", null).ShouldBe(new AffectedRange(null, "8.1", true, "8.1.29", null));
        NvdParser.VendorRange("0", "1.30.7", null).ShouldBe(new AffectedRange(null, null, true, "1.30.7", null));
        NvdParser.VendorRange("11.0.0-M1", null, "11.0.1").ShouldBe(new AffectedRange(null, "11.0.0-M1", true, null, "11.0.1"));
        NvdParser.VendorRange("8.1.0", null, "8.1.*").ShouldBe(new AffectedRange(null, "8.1.0", true, "8.2", null));
        NvdParser.VendorRange("2.4.49", null, null).ShouldBe(new AffectedRange("2.4.49", null, true, null, null));
        NvdParser.VendorRange("n/a", null, null).ShouldBeNull();
        NvdParser.VendorRange("Apache HTTP Server 2.4 2.4.49", null, null).ShouldBeNull();
    }

    [Fact]
    public void Versions_AreMatchedExactly()
    {
        var exact = Cve("CVE-2021-41773", [new AffectedRange("2.4.49", null, true, null, null)]);
        CveMatcher.Match(exact, Apache, "2.4.49", null)!.Fix.ShouldBe("later than 2.4.49");
        CveMatcher.Match(exact, Apache, "2.4.48", null).ShouldBeNull();
        CveMatcher.Match(exact, Apache, "2.4.50", null).ShouldBeNull();

        var range = Cve("CVE-2021-23017", [new AffectedRange(null, "0.6.18", true, "1.20.1", null)]);
        CveMatcher.Match(range, Nginx, "1.18.0", null)!.Fix.ShouldBe("1.20.1");
        CveMatcher.Match(range, Nginx, "1.20.1", null).ShouldBeNull();

        // A portable OpenSSH release is inside and outside the same ranges as the release itself.
        var ssh = Cve("CVE-2023-38408", [new AffectedRange(null, null, true, "9.3", null), new AffectedRange("9.3p1", null, true, null, null)]);
        CveMatcher.Match(ssh, OpenSsh, "8.9p1", null).ShouldNotBeNull();
        CveMatcher.Match(ssh, OpenSsh, "9.3p1", null).ShouldNotBeNull();
        CveMatcher.Match(ssh, OpenSsh, "9.3p2", null).ShouldBeNull();

        // "Every version" says nothing about this one.
        CveMatcher.Match(Cve("CVE-2007-0001", [new AffectedRange(null, null, true, null, null)]), Apache, "2.4.49", null).ShouldBeNull();
    }

    [Fact]
    public void Conditions_DependOnTheSystem()
    {
        var windows = Cve("CVE-2024-40898", [new AffectedRange(null, "2.4.0", true, "2.4.62", null, "Microsoft Windows", "windows")]);
        CveMatcher.Match(windows, Apache, "2.4.58", windows: false).ShouldBeNull();
        CveMatcher.Match(windows, Apache, "2.4.58", windows: true)!.Condition.ShouldBeNull();
        CveMatcher.Match(windows, Apache, "2.4.58", windows: null)!.Condition.ShouldBe("Microsoft Windows");

        var alpine = Cve("CVE-2026-0002", [new AffectedRange(null, null, true, "10.6", null, "alpine linux", "alpine")]);
        CveMatcher.Match(alpine, OpenSsh, "8.9p1", false, "Ubuntu").ShouldBeNull();
        CveMatcher.Match(alpine, OpenSsh, "8.9p1", null)!.Condition.ShouldBe("alpine linux");
    }

    [Theory]
    [InlineData(9.8, false, 0.01, FindingSeverity.Critical)]
    [InlineData(7.5, false, 0.01, FindingSeverity.High)]
    [InlineData(5.3, false, 0.01, FindingSeverity.Medium)]
    [InlineData(5.3, false, 0.6, FindingSeverity.High)]
    [InlineData(5.3, true, 0.01, FindingSeverity.Critical)]
    [InlineData(3.1, false, 0.01, FindingSeverity.Low)]
    public void Severity_FollowsTheRisk(double score, bool usedInAttacks, double chance, FindingSeverity expected)
    {
        var match = new CveMatch(Cve("CVE-2026-0003", [], score), "2.4.70", null, null);
        var known = usedInAttacks ? new KnownExploit("2026-01-01", null, false, null) : null;

        VulnerabilityRules.Rate(match, "2.4.49", known, new ExploitProbability(chance, 0.5)).Severity.ShouldBe(expected);
    }

    [Fact]
    public void NoScore_IsMedium_AndAnOpenConditionIsOneStepLower()
    {
        VulnerabilityRules.Rate(new CveMatch(Cve("CVE-2026-0004", [], null), null, null, null), "2.4.49", null, null).Severity.ShouldBe(FindingSeverity.Medium);
        VulnerabilityRules.Rate(new CveMatch(Cve("CVE-2026-0005", [], 9.8), null, null, "Microsoft Windows"), "2.4.49", null, null).Severity.ShouldBe(FindingSeverity.High);
    }

    [Fact]
    public void Result_SaysWhereHowSureAndWhatToDo()
    {
        var first = Rated(Cve("CVE-2021-41773", [new AffectedRange("2.4.49", null, true, null, null)], 9.8), new KnownExploit("2021-11-03", "2021-11-17", true, null));
        var second = Rated(Cve("CVE-2026-0006", [new AffectedRange(null, null, true, "2.4.69", null)], 7.5), null);
        var rated = VulnerabilityRules.Ordered([second, first]);
        rated[0].ShouldBe(first);
        var overview = VulnerabilityRules.Overview(rated, null);
        overview.FixesAll.ShouldBe("2.4.69");
        overview.FixedByUpdate.ShouldBe(2); // also the one whose entry names only 2.4.49
        SoftwareSighting[] sightings =
        [
            new("www.example.com", null, "2.4.49", "Server header", "Server: Apache/2.4.49", Now),
            new("shop.example.com", null, "2.4.49", "Server header", "Server: Apache/2.4.49", Now),
        ];

        var sure = VulnerabilityRules.Evaluate(first, Apache, new VulnerabilityPlace("203.0.113.10", "www.example.com"), sightings, distribution: null, overview);
        sure.Key.ShouldBe("CVE-2021-41773/apache");
        VulnerabilityRules.ProductOf(sure.Key).ShouldBe("apache");
        sure.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        sure.Evidence.Columns["ip"].Text.ShouldBe("203.0.113.10");
        sure.Evidence.Columns["vendor"].Text.ShouldBe("Apache Software Foundation");
        sure.Evidence.Detail.Vendor.ShouldBe("Apache Software Foundation");
        SoftwareCatalog.All.ShouldAllBe(p => SoftwareVendors.Of(p.Name) != null); // every product has a named vendor
        SoftwareCatalog.VendorOf(SoftwareCatalog.Find("nginx")!).ShouldBe("F5 (NGINX)");
        sure.Evidence.Columns["where"].Text.ShouldBe("www.example.com +1"); // the site only; the software is in the details
        sure.Evidence.Columns["flags"].Text.ShouldBe("Used in attacks · Version match");
        sure.Evidence.Facets["exploit"].ShouldBe(["Yes"]);
        sure.Evidence.Facets["patch"].ShouldBe(["Yes"]);
        sure.Evidence.Detail.Action.ShouldContain("2.4.69");
        sure.Evidence.Detail.Sightings.Count.ShouldBe(2);
        sure.Evidence.Detail.Links[0].Url.ShouldBe("https://nvd.nist.gov/vuln/detail/CVE-2021-41773");
        sure.Evidence.Detail.Related!.ShouldBeEmpty(); // no list given

        // The other CVEs of the same software on the server, without the row's own one.
        var withOthers = VulnerabilityRules.Evaluate(first, Apache, new VulnerabilityPlace("203.0.113.10", "www.example.com"), sightings, distribution: null, overview, rated);
        withOthers.Evidence.Detail.Related!.Select(r => r.Cve).ShouldBe(["CVE-2026-0006"]);
        withOthers.Evidence.Detail.Related![0].Cvss.ShouldBe(7.5);

        // Ubuntu fixes without a new version number: the row says so.
        var packaged = VulnerabilityRules.Evaluate(first, Apache, new VulnerabilityPlace(null, "www.example.com"), sightings, "Ubuntu", overview);
        packaged.Evidence.Detail.Confidence.ShouldBe(VulnerabilityRules.Possible);
        packaged.Evidence.Columns["ip"].Text.ShouldBe(VulnerabilityRules.BehindCdn);
        packaged.Evidence.Detail.Action.ShouldContain("Ubuntu");
    }

    [Fact]
    public void ExploitLists_AreRead()
    {
        var known = ExploitData.ParseCatalogue(Encoding.UTF8.GetBytes(
            """{"vulnerabilities":[{"cveID":"CVE-2021-41773","dateAdded":"2021-11-03","dueDate":"2021-11-17","knownRansomwareCampaignUse":"Known","requiredAction":"Apply updates."},{}]}"""));
        known.Count.ShouldBe(1);
        known["CVE-2021-41773"].Ransomware.ShouldBeTrue();

        var scores = ExploitData.ParseScores(Encoding.UTF8.GetBytes("""{"status":"OK","data":[{"cve":"CVE-2021-41773","epss":"0.943990000","percentile":"0.999850000"}]}"""));
        scores["CVE-2021-41773"].Score.ShouldBe(0.94399);
        VulnerabilityRules.Percent(0.94399).ShouldBe("94.4%");
        VulnerabilityRules.Percent(0.00043).ShouldBe("0.04%");
    }

    [Fact]
    public void Vulnerabilities_IsTheVulnIntelSubModule()
    {
        ScanModules.SubModulesOf(ScanModules.VulnIntel).ShouldBe([ScanModules.Vulnerabilities, ScanModules.LibraryScanner, ScanModules.AppMisconfig]);
        ScanModules.ReferencePrefix(ScanModules.Vulnerabilities).ShouldBe("VR-VU");
        ScanModules.IdentifierTypes[ScanModules.VulnIntel].ShouldContain(ScanModules.IpAddressType);

        var today = new DateOnly(2026, 12, 10);
        VulnerabilitiesColumns.AgeBand(Now, today).ShouldBe("Under 7 days");
        VulnerabilitiesColumns.AgeBand(Now.AddDays(-30), today).ShouldBe("30–90 days");
        VulnerabilitiesColumns.AgeBand(Now.AddDays(-200), today).ShouldBe("Over 90 days");
    }

    private static string Text((SoftwareProduct Product, string? Version)? software) =>
        software is { } found ? $"{found.Product.Code} {found.Version ?? "hidden"}" : "unknown";

    private static RatedCve Rated(CveRecord cve, KnownExploit? known) =>
        VulnerabilityRules.Rate(CveMatcher.Match(cve, Apache, "2.4.49", null)!, "2.4.49", known, null);

    private static CveRecord Cve(string id, AffectedRange[] affected, double? score = 7.5) => new(
        id,
        Now.AddYears(-1),
        "A problem.",
        score is { } s ? new CvssScore(s, "3.1", "CVSS:3.1/AV:N", "Network", "Low", "None", "None") : null,
        [],
        Disputed: false,
        KnownExploit: null,
        Exploitation: null,
        ExploitLinks: [],
        AdvisoryLinks: [],
        HasPatch: false,
        VendorData: false,
        affected);

    private const string NvdAnswer = """
        {"resultsPerPage":4,"startIndex":0,"totalResults":4,"format":"NVD_CVE","version":"2.0","vulnerabilities":[
         {"cve":{"id":"CVE-2021-41773","published":"2021-10-05T09:15:07.593","vulnStatus":"Analyzed","cveTags":[],
          "descriptions":[{"lang":"en","value":"Path traversal in Apache HTTP Server 2.4.49."}],
          "metrics":{"cvssMetricV31":[
            {"type":"Secondary","cvssData":{"version":"3.1","vectorString":"CVSS:3.1/AV:N","baseScore":7.5}},
            {"type":"Primary","cvssData":{"version":"3.1","vectorString":"CVSS:3.1/AV:N","baseScore":9.8,"attackVector":"NETWORK","privilegesRequired":"NONE"}}],
            "ssvcV203":[{"ssvcData":{"options":[{"exploitation":"active"},{"automatable":"yes"}]}}]},
          "cisaExploitAdd":"2021-11-03","cisaActionDue":"2021-11-17","cisaRequiredAction":"Apply updates.",
          "weaknesses":[{"type":"Primary","description":[{"lang":"en","value":"CWE-22"}]}],
          "configurations":[{"nodes":[{"operator":"OR","negate":false,"cpeMatch":[
            {"vulnerable":true,"criteria":"cpe:2.3:a:apache:http_server:2.4.49:*:*:*:*:*:*:*"},
            {"vulnerable":true,"criteria":"cpe:2.3:a:oracle:other:1.0:*:*:*:*:*:*:*"}]}]}],
          "references":[{"url":"http://example.org/exploit","tags":["Exploit"]},{"url":"https://example.org/exploit","tags":["Exploit"]}]}},
         {"cve":{"id":"CVE-2024-40898","published":"2024-07-18T10:15:02.357","vulnStatus":"Analyzed","descriptions":[],"metrics":{},"references":[],
          "configurations":[{"operator":"AND","nodes":[
            {"operator":"OR","negate":false,"cpeMatch":[{"vulnerable":true,"criteria":"cpe:2.3:a:apache:http_server:*:*:*:*:*:*:*:*","versionStartIncluding":"2.4.0","versionEndExcluding":"2.4.62"}]},
            {"operator":"OR","negate":false,"cpeMatch":[{"vulnerable":false,"criteria":"cpe:2.3:o:microsoft:windows:-:*:*:*:*:*:*:*"}]}]}]}},
         {"cve":{"id":"CVE-2026-0001","published":"2026-11-01T00:00:00.000","vulnStatus":"Awaiting Analysis","descriptions":[],"metrics":{},"references":[],
          "affected":[{"source":"security@apache.org","affectedData":[{"vendor":"Apache Software Foundation","product":"Apache HTTP Server","defaultStatus":"unaffected",
            "versions":[{"version":"2.4.0","lessThan":"2.4.70","versionType":"semver","status":"affected"},{"version":"2.4.70","status":"unaffected"}]}]}]}},
         {"cve":{"id":"CVE-2026-0009","published":"2026-11-01T00:00:00.000","vulnStatus":"Rejected","descriptions":[],"metrics":{},"references":[]}}]}
        """;

    [Theory]
    [InlineData("www.example.com +1 · Apache HTTP Server 2.4.49", "www.example.com +1")]
    [InlineData("koyanabank.com · OpenSSH 7.6p1", "koyanabank.com")]
    [InlineData("shop.example.com", "shop.example.com")]
    [InlineData("OpenSSH 7.6p1", "")] // an address without a site: only the software was shown
    [InlineData("nginx", "")]
    [InlineData(null, "")]
    public void Vulnerabilities_LineUnderTheAsset_ShowsTheSiteOnly(string? stored, string shown) =>
        VulnerabilitiesColumns.SiteOnly(stored).ShouldBe(shown);
}
using System.Text;

using SolvoSky.Easm.Application.Modules.VulnIntel;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

namespace SolvoSky.Easm.UnitTests.Modules.VulnIntel;

/// <summary>VulnIntel › Library Scanner: finding libraries and versions, reading OSV.dev, and the severity rules.</summary>
public sealed class LibraryScannerTests
{
    private static readonly Uri Home = new("https://www.example.com/");
    private static readonly JsLibrary JQuery = JsLibraries.Find("jquery")!;
    private static readonly JsLibrary Bootstrap = JsLibraries.Find("bootstrap")!;

    [Fact]
    public void LibraryScanner_IsAVulnIntelSubModule()
    {
        ScanModules.SubModulesOf(ScanModules.VulnIntel).ShouldBe([ScanModules.Vulnerabilities, ScanModules.LibraryScanner, ScanModules.AppMisconfig]);
        ScanModules.ReferencePrefix(ScanModules.LibraryScanner).ShouldBe("VR-VL");
        LibraryScannerColumns.Columns.ShouldBe(["library", "version", "risk", "fix"], ignoreOrder: true);
        JsLibraries.All.Select(l => l.Code).Distinct().Count().ShouldBe(JsLibraries.All.Count);
    }

    [Theory]
    [InlineData("https://www.example.com/js/jquery-1.12.4.min.js", "jquery", "1.12.4")]
    [InlineData("https://www.example.com/assets/jquery-ui-1.12.1.min.js", "jquery-ui", "1.12.1")]
    [InlineData("https://www.example.com/js/jquery-3.5.1.slim.min.js", "jquery", "3.5.1")]
    [InlineData("https://cdn.jsdelivr.net/npm/bootstrap@4.1.0/dist/js/bootstrap.bundle.min.js", "bootstrap", "4.1.0")]
    [InlineData("https://unpkg.com/@angular/core@12.2.0/bundles/core.umd.js", "angular", "12.2.0")]
    [InlineData("https://ajax.googleapis.com/ajax/libs/angularjs/1.7.8/angular.min.js", "angularjs", "1.7.8")]
    [InlineData("https://cdnjs.cloudflare.com/ajax/libs/moment.js/2.29.1/moment.min.js", "moment", "2.29.1")]
    [InlineData("https://code.jquery.com/ui/1.12.1/jquery-ui.min.js", "jquery-ui", "1.12.1")]
    [InlineData("https://maxcdn.bootstrapcdn.com/bootstrap/3.3.7/js/bootstrap.min.js", "bootstrap", "3.3.7")]
    [InlineData("https://blog.example.com/wp-includes/js/jquery/jquery.min.js?ver=3.7.1", "jquery", "3.7.1")]
    public void ScriptAddresses_NameTheLibraryAndVersion(string address, string code, string version)
    {
        var sighting = LibraryDetector.FromAddress(new Uri(address)).ShouldNotBeNull();
        sighting.Library.Code.ShouldBe(code);
        sighting.Version.ShouldBe(version);
        sighting.Source.ShouldBe(SightingSource.FileAddress);
    }

    [Theory]
    [InlineData("https://www.example.com/js/main.js")]
    [InlineData("https://www.example.com/js/jquery.min.js")] // no version: its header is read instead
    [InlineData("https://www.example.com/static/2.0/js/jquery.min.js")] // a site's own folder version is not trusted
    [InlineData("https://www.example.com/plugins/jquery.min.js?ver=6.4.2")] // ?ver= outside WordPress's bundled files
    [InlineData("https://www.example.com/js/myjquery-1.2.3.js")]
    public void UnclearAddresses_AreNotGuessed(string address) =>
        LibraryDetector.FromAddress(new Uri(address)).ShouldBeNull();

    [Fact]
    public void ScriptTags_AreReadSafely()
    {
        const string html = """
            <script src="/js/app.js"></script>
            <script type="text/javascript" src='https://cdn.jsdelivr.net/npm/vue@2.6.14/dist/vue.min.js'></script>
            <script src=js/jquery-1.11.0.min.js></script>
            <script src="javascript:alert(1)"></script>
            <script src="/js/app.js"></script>
            <script>var inline = 1;</script>
            """;

        var scripts = LibraryDetector.ScriptAddresses(html, Home);

        scripts.Select(s => s.ToString()).ShouldBe(
        [
            "https://www.example.com/js/app.js",
            "https://cdn.jsdelivr.net/npm/vue@2.6.14/dist/vue.min.js",
            "https://www.example.com/js/jquery-1.11.0.min.js",
        ]);
    }

    [Fact]
    public void LicenceComments_NameTheVersion_EvenInABundle()
    {
        const string bundle = """
            /*! jQuery v1.12.4 | (c) jQuery Foundation | jquery.org/license */
            !function(a,b){}(window);
            /*!
             * Bootstrap v3.3.7 (http://getbootstrap.com)
             */
            /*! DOMPurify 2.0.8 | (c) Cure53 */
            """;
        var script = new Uri("https://www.example.com/js/vendor.js");

        var found = LibraryDetector.FromText(bundle, SightingSource.FileHeader, script);

        found.Select(f => (f.Library.Code, f.Version)).ShouldBe([("jquery", "1.12.4"), ("bootstrap", "3.3.7")], ignoreOrder: true);
        found.ShouldAllBe(f => f.Script == script && f.Source == SightingSource.FileHeader);
    }

    [Fact]
    public void ThePage_ShowsAngularsVersionMarker() =>
        LibraryDetector.FromPage("<app-root ng-version=\"8.2.14\"></app-root>")
            .ShouldHaveSingleItem().ShouldSatisfyAllConditions(s => s.Library.Code.ShouldBe("angular"), s => s.Version.ShouldBe("8.2.14"));

    [Fact]
    public void OnlyTheSitesOwnScripts_MayBeRead()
    {
        LibraryDetector.MayRead(new Uri("https://www.example.com/js/vendor.js"), "www.example.com").ShouldBeTrue();
        LibraryDetector.MayRead(new Uri("https://cdn.example.net/js/vendor.js"), "www.example.com").ShouldBeFalse();
        LibraryDetector.MayRead(new Uri("https://www.example.com:8443/js/vendor.js"), "www.example.com").ShouldBeFalse();
        LibraryDetector.MayRead(new Uri("https://www.example.com/page.php"), "www.example.com").ShouldBeFalse();
    }

    [Fact]
    public void OsvAnswers_AreReadForThePackageOnly()
    {
        const string json = """
            {"vulns":[
              {"id":"GHSA-gxr4-xjj5-5px2","summary":"Potential XSS vulnerability in jQuery","aliases":["CVE-2020-11022"],
               "published":"2020-04-29T22:18:55Z","database_specific":{"severity":"MODERATE"},
               "affected":[{"package":{"ecosystem":"npm","name":"jquery"},"ranges":[{"type":"SEMVER","events":[{"introduced":"1.2.0"},{"fixed":"3.5.0"}]}]}],
               "references":[{"type":"WEB","url":"https://example.org/post"},{"type":"ADVISORY","url":"https://nvd.nist.gov/vuln/detail/CVE-2020-11022"},{"type":"WEB","url":"javascript:alert(1)"}]},
              {"id":"GHSA-6c3j-c64m-qhgq","summary":"Prototype Pollution in jQuery","aliases":["CVE-2019-11358"],
               "database_specific":{"severity":"HIGH"},
               "affected":[{"package":{"ecosystem":"npm","name":"jquery"},"ranges":[{"type":"SEMVER","events":[{"introduced":"0"},{"fixed":"3.4.0"}]}]}]},
              {"id":"GHSA-xxxx-withdrawn","withdrawn":"2021-01-01T00:00:00Z","summary":"Withdrawn",
               "affected":[{"package":{"ecosystem":"npm","name":"jquery"}}]},
              {"id":"GHSA-other-package","summary":"Not this package",
               "affected":[{"package":{"ecosystem":"npm","name":"jquery-ui"}}]}
            ]}
            """;

        var advisories = OsvParser.Parse(Encoding.UTF8.GetBytes(json), "jquery", "1.12.4");

        advisories.Select(a => a.Label).ShouldBe(["CVE-2019-11358", "CVE-2020-11022"]); // most severe first
        advisories[0].Severity.ShouldBe(FindingSeverity.High);
        advisories[1].Severity.ShouldBe(FindingSeverity.Medium);
        advisories[1].Fixed.ShouldBe("3.5.0");
        advisories[1].Published.ShouldBe(new DateOnly(2020, 4, 29));
        advisories[1].References.ShouldBe(["https://nvd.nist.gov/vuln/detail/CVE-2020-11022", "https://example.org/post"]);
    }

    [Fact]
    public void AnEmptyOsvAnswer_MeansNoKnownAdvisory() =>
        OsvParser.Parse(Encoding.UTF8.GetBytes("{}"), "jquery", "3.7.1").ShouldBeEmpty();

    [Fact]
    public void AVulnerableVersion_TakesTheWorstSeverity_AndTheVersionThatFixesAll()
    {
        var report = Report(JQuery, "1.12.4", "3.7.1", Advisory("CVE-2020-11022", FindingSeverity.Medium, "3.5.0"), Advisory("CVE-2019-11358", FindingSeverity.High, "3.4.0"));

        var outcome = LibraryRules.Evaluate("www.example.com", report).ShouldNotBeNull();

        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Key.ShouldBe("jquery:1.12.4");
        outcome.Title.ShouldBe("jQuery 1.12.4 on www.example.com");
        outcome.Evidence.Columns["risk"].Text.ShouldBe(LibraryRules.VulnerableRisk);
        outcome.Evidence.Columns["fix"].Text.ShouldBe("3.5.0");
        outcome.Evidence.Checks.Single().Records.Count.ShouldBe(2);
        outcome.Evidence.Checks.Single().Cves.ShouldBe(["CVE-2019-11358", "CVE-2020-11022"], ignoreOrder: true);
    }

    [Fact]
    public void AMajorVersionBehind_IsLow_AndACurrentVersionIsNoFinding()
    {
        LibraryRules.Evaluate("www.example.com", Report(Bootstrap, "4.6.2", "5.3.3")).ShouldNotBeNull()
            .ShouldSatisfyAllConditions(o => o.Rule.Severity.ShouldBe(FindingSeverity.Low), o => o.Evidence.Columns["risk"].Text.ShouldBe(LibraryRules.OutdatedRisk));

        LibraryRules.Evaluate("www.example.com", Report(Bootstrap, "5.3.0", "5.3.3")).ShouldBeNull(); // same major
        LibraryRules.Evaluate("www.example.com", Report(Bootstrap, "4.6.2", null)).ShouldBeNull(); // latest not known
    }

    [Fact]
    public void NoFixedVersion_IsSaid()
    {
        var outcome = LibraryRules.Evaluate("www.example.com", Report(JQuery, "3.7.1", "3.7.1", Advisory("CVE-2099-0001", FindingSeverity.Low, null))).ShouldNotBeNull();

        outcome.Evidence.Checks.Single().Records.Single().ShouldEndWith("no fixed version yet");
    }

    [Fact]
    public void NpmAddresses_AreBuiltOnlyForValidPackageNames()
    {
        NpmRegistry.AddressOf("jquery")!.ToString().ShouldBe("https://registry.npmjs.org/jquery/latest");
        NpmRegistry.AddressOf("@angular/core")!.AbsoluteUri.ShouldBe("https://registry.npmjs.org/@angular%2Fcore/latest");
        NpmRegistry.AddressOf("../../etc").ShouldBeNull();
        NpmRegistry.AddressOf("jquery?x=1").ShouldBeNull();
    }

    private static LibraryReport Report(JsLibrary library, string version, string? latest, params LibraryAdvisory[] advisories) =>
        new(library, version, [new LibrarySighting(library, version, SightingSource.FileAddress, new Uri($"https://www.example.com/js/{library.Code}-{version}.min.js"))], advisories, latest);

    private static LibraryAdvisory Advisory(string cve, FindingSeverity severity, string? fixedIn) =>
        new($"GHSA-{cve}", [cve], "Cross-site scripting", severity, fixedIn, null, []);
}
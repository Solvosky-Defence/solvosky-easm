using SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.InfraSight;

/// <summary>Tech Stack: links, public CDN libraries, third-party services, generator tags, DNS clues and skipped pages.</summary>
public sealed class TechStackDetectionTests
{
    private static PageResult Page(string html, string url = "https://www.bsbl.bank.in/", Dictionary<string, string>? headers = null, int? status = 200, string? redirectsTo = null) =>
        new(new Uri(url), status, headers ?? new Dictionary<string, string>(StringComparer.Ordinal), [], html, redirectsTo, null, null);

    [Fact]
    public void BankLikePage_FindsServerLanguagesAndLibraries_FromTheWholePage()
    {
        // Only Apache and HSTS used to be found (headers only); the page itself shows much more.
        var headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["server"] = "Apache",
            ["strict-transport-security"] = "max-age=31536000",
            ["content-type"] = "text/html",
        };
        var html = """
            <link rel="stylesheet" href="/css/bootstrap.min.css">
            <script src="/js/jquery-3.6.0.min.js"></script>
            <a href="/about-us.php">About</a>
            <a href="https://netbanking.bsbl.bank.in/Login.aspx">Net banking</a>
            """;

        var techs = TechDetector.Detect(Page(html, headers: headers), [], "bsbl.bank.in");
        var names = techs.Select(t => t.Name).ToList();

        names.ShouldContain("Apache HTTP Server");
        names.ShouldContain("HSTS");
        names.ShouldContain("Bootstrap");
        techs.Single(t => t.Name == "jQuery").Version.ShouldBe("3.6.0");
        techs.Single(t => t.Name == "PHP").FoundIn.ShouldBe("link to a .php page");
        techs.Single(t => t.Name == "ASP.NET").FoundIn.ShouldBe("link to a .aspx page"); // a subdomain of the bank counts
    }

    [Fact]
    public void BankFooterScripts_AreRecognisedByFileName_EvenWithoutTheJsEnding()
    {
        // The real footer of bsbl.bank.in (7 Dec 2026): jQuery is linked without ".js".
        var html = """
            <script src="https://www.bsbl.bank.in/js/vendor/jquery-3.7.1.min"></script>
            <script src="https://www.bsbl.bank.in/js/bootstrap.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/owl.carousel.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/jquery.stellar.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/Chart.bundle.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/Chart.js"></script>
            <script src="https://www.bsbl.bank.in/js/magnific.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/wow.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/jquery.meanmenu.js"></script>
            <script src="https://www.bsbl.bank.in/js/form-validator.min.js"></script>
            <script src="https://www.bsbl.bank.in/js/plugins.js"></script>
            <script src="https://www.bsbl.bank.in/js/main.js"></script>
            """;

        var techs = TechDetector.Detect(Page(html), [], "bsbl.bank.in").ToDictionary(t => t.Name, StringComparer.Ordinal);

        techs["jQuery"].Version.ShouldBe("3.7.1");
        string[] expected = ["Bootstrap", "Owl Carousel", "Stellar.js", "Chart.js", "Magnific Popup", "WOW.js", "meanMenu", "jQuery Form Validator"];
        foreach (var name in expected)
        {
            techs.ContainsKey(name).ShouldBeTrue($"{name} was not detected");
        }

        techs.Keys.ShouldNotContain("main"); // the site's own scripts are never listed
        techs.Keys.ShouldNotContain("plugins");
    }

    [Theory]
    [InlineData("https://x.in/js/vendor/jquery-3.7.1.min", "jquery", "3.7.1")]
    [InlineData("https://x.in/js/owl.carousel.min.js", "owl.carousel", null)]
    [InlineData("https://x.in/js/Chart.bundle.min.js", "chart", null)]
    [InlineData("https://x.in/css/bootstrap-4.6.2.min.css", "bootstrap", "4.6.2")]
    [InlineData("https://x.in/js/jquery-ui.min.js", "jquery-ui", null)]
    [InlineData("https://x.in/js/react-dom.production.min.js", "react-dom", null)]
    public void FileNames_GiveTheLibraryAndVersion(string url, string name, string? version)
    {
        TechLinks.FileLibrary(new Uri(url)).ShouldBe((name, version));
    }

    [Theory]
    [InlineData("https://x.in/about-us.php")]
    [InlineData("https://x.in/images/logo.png")]
    [InlineData("https://x.in/js/")]
    public void OtherLinks_AreNotLibraryFiles(string url)
    {
        TechLinks.FileLibrary(new Uri(url)).ShouldBeNull();
    }

    [Fact]
    public void Evidence_SaysHowMuchOfThePageWasRead()
    {
        var apache = new DetectedTech("Apache HTTP Server", TechSignatures.WebServer, null, "Server header", "Server: Apache", "apache-http-server");
        var verdict = EndOfLifeCatalog.Evaluate(null, null, new DateOnly(2026, 12, 8));

        var whole = TechStackRules.Evaluate(Page("<html></html>"), [(apache, verdict)]);
        var cut = TechStackRules.Evaluate(Page("<html></html>") with { HtmlTruncated = true }, [(apache, verdict)]);

        whole.Evidence.Checks[0].Lines.ShouldContain("Read the whole page (1 KB of HTML).");
        cut.Evidence.Checks[0].Lines.ShouldContain("Read the first 1 KB of the page; the rest was not read.");
    }

    [Fact]
    public void LinksToOtherSites_DoNotCountAsTheSitesOwnTechnology()
    {
        var html = """<a href="https://partner.example.org/form.php">Partner</a><a href="https://evilbsbl.bank.in/x.aspx">x</a>""";

        var names = TechDetector.Detect(Page(html), [], "bsbl.bank.in").Select(t => t.Name).ToList();

        names.ShouldNotContain("PHP");
        names.ShouldNotContain("ASP.NET");
    }

    [Theory]
    [InlineData("https://cdn.jsdelivr.net/npm/swiper@11.0.5/swiper-bundle.min.js", "swiper", "11.0.5")]
    [InlineData("https://cdnjs.cloudflare.com/ajax/libs/jquery/3.7.1/jquery.min.js", "jquery", "3.7.1")]
    [InlineData("https://unpkg.com/@splidejs/splide@4.1.4/dist/js/splide.min.js", "@splidejs/splide", "4.1.4")]
    [InlineData("https://code.jquery.com/jquery-3.7.1.min.js", "jquery", "3.7.1")]
    [InlineData("https://code.jquery.com/ui/1.13.2/jquery-ui.min.js", "jquery-ui", "1.13.2")]
    [InlineData("https://stackpath.bootstrapcdn.com/bootstrap/4.5.2/css/bootstrap.min.css", "bootstrap", "4.5.2")]
    public void PublicCdnPaths_GiveThePackageAndVersion(string url, string package, string version)
    {
        TechLinks.CdnPackage(new Uri(url)).ShouldBe((package, version));
    }

    [Fact]
    public void PublicCdnLibraries_AreNamed_AndUnknownPackagesKeepTheirPackageName()
    {
        var html = """
            <script src="https://cdn.jsdelivr.net/npm/swiper@11.0.5/swiper-bundle.min.js"></script>
            <script src="https://unpkg.com/@splidejs/splide@4.1.4/dist/js/splide.min.js"></script>
            """;

        var techs = TechDetector.Detect(Page(html), []);

        techs.Single(t => t.Name == "Swiper").Version.ShouldBe("11.0.5");
        techs.Single(t => t.Name == "@splidejs/splide").Category.ShouldBe(TechSignatures.JsLibrary);
        techs.Single(t => t.Name == "jsDelivr").Category.ShouldBe(TechLinks.PublicCdn);
    }

    [Fact]
    public void ThirdPartyServices_AreFoundByTheHostTheyLoadFrom()
    {
        var html = """
            <script src="https://static.hotjar.com/c/hotjar-123.js"></script>
            <script src="https://js.stripe.com/v3/"></script>
            <script src="https://checkout.razorpay.com/v1/checkout.js"></script>
            <link href="https://fonts.googleapis.com/css2?family=Inter" rel="stylesheet">
            <script src="https://embed.tawk.to/abc/default"></script>
            """;

        var techs = TechDetector.Detect(Page(html), []).ToDictionary(t => t.Name, StringComparer.Ordinal);

        techs["Hotjar"].Category.ShouldBe("Analytics");
        techs["Stripe"].Category.ShouldBe("Payments");
        techs["Razorpay"].Category.ShouldBe("Payments");
        techs["Google Fonts"].Category.ShouldBe("Fonts");
        techs["Tawk.to"].FoundIn.ShouldBe("loaded from embed.tawk.to");
    }

    [Fact]
    public void GeneratorTags_AreReadInAnyAttributeOrder()
    {
        var html = """
            <meta content="Hugo 0.120.4" name="generator">
            <meta name="generator" content="Elementor 3.18.3; features: e_dom_optimization">
            <meta name='generator' content='Joomla! - Open Source Content Management'>
            """;

        var techs = TechDetector.Detect(Page(html), []).ToDictionary(t => t.Name, StringComparer.Ordinal);

        techs["Hugo"].Version.ShouldBe("0.120.4");
        techs["Hugo"].Category.ShouldBe(TechLinks.SiteGenerator);
        techs["Elementor"].Version.ShouldBe("3.18.3");
        techs.ContainsKey("Joomla").ShouldBeTrue();
        techs.ContainsKey("WordPress").ShouldBeTrue(); // implied by Elementor
    }

    [Fact]
    public void DnsRecords_ShowEmailProviderSendersDnsHostAndVerifiedServices_WithoutTokens()
    {
        var techs = TechDns.Detect(
            ["aspmx.l.google.com", "alt1.aspmx.l.google.com"],
            ["v=spf1 include:_spf.google.com include:sendgrid.net ~all", "google-site-verification=SECRET-TOKEN-123", "MS=ms12345678"],
            ["ns-123.awsdns-45.com", "ns-2.awsdns-12.org"]).ToDictionary(t => t.Name, StringComparer.Ordinal);

        techs["Google Workspace"].Category.ShouldBe(TechSignatures.Email);
        techs["SendGrid"].Category.ShouldBe(TechSignatures.EmailDelivery);
        techs["Amazon Route 53"].Category.ShouldBe(TechSignatures.Dns);
        techs["Google Search Console"].Category.ShouldBe(TechSignatures.Verified);
        techs["Microsoft 365"].Category.ShouldBe(TechSignatures.Verified);
        techs["Google Search Console"].Snippet!.ShouldNotContain("SECRET-TOKEN-123");
    }

    [Theory]
    [InlineData(200, null, null)]
    [InlineData(301, "login.other.com", "redirects_to_other_host")]
    [InlineData(302, null, "redirect_not_followed")]
    [InlineData(403, null, "blocked")]
    [InlineData(429, null, "rate_limited")]
    [InlineData(404, null, "error_page")]
    [InlineData(503, null, "server_error")]
    public void PagesThatAreNotTheSitesOwn_AreNotFingerprinted(int status, string? redirectsTo, string? reason)
    {
        Page(string.Empty, status: status, redirectsTo: redirectsTo).NotOwnPageReason.ShouldBe(reason);
        PageResult.Failed("timeout").NotOwnPageReason.ShouldBe("timeout");
    }

    [Theory]
    [InlineData("bsbl.bank.in", true)]
    [InlineData("www.bsbl.bank.in", true)]
    [InlineData("NETBANKING.bsbl.bank.in", true)]
    [InlineData("evilbsbl.bank.in", false)]
    [InlineData("bank.in", false)]
    [InlineData("bsbl.bank.in.attacker.com", false)]
    public void Redirects_AreFollowedOnlyInsideTheScannedDomain(string host, bool followed)
    {
        TechStackScanner.InDomain(host, "bsbl.bank.in").ShouldBe(followed);
    }

    [Fact]
    public void FollowedRedirect_IsExplainedInTheEvidence()
    {
        var page = Page(string.Empty, headers: new Dictionary<string, string>(StringComparer.Ordinal) { ["server"] = "Apache" });
        var apache = new DetectedTech("Apache HTTP Server", TechSignatures.WebServer, null, "Server header", "Server: Apache", "apache-http-server");
        var verdict = EndOfLifeCatalog.Evaluate(null, null, new DateOnly(2026, 12, 8));

        var outcome = TechStackRules.Evaluate(page, [(apache, verdict)], "bsbl.bank.in");

        outcome.Evidence.Checks[0].Lines.ShouldContain("bsbl.bank.in redirects to www.bsbl.bank.in; the technologies are those of that page.");
    }
}
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.VulnIntel;

/// <summary>Vulnerability Radar › App Misconfiguration: each category's rule, proof before a finding, and nothing secret stored.</summary>
public sealed class AppMisconfigTests
{
    private const string Site = "www.example.com";

    // Fake keys, built in parts so the source file never holds a key-shaped string (secret scanners would block the push).
    private static readonly string FakeAwsKey = "AKIA" + "IOSFODNN7EXAMPLE";
    private static readonly string FakeStripeKey = "sk_" + "live_" + "abcdefghijklmnopqrstuvwx12";

    private static readonly Dictionary<string, string> GoodHeaders = new(StringComparer.Ordinal)
    {
        ["content-type"] = "text/html; charset=utf-8",
        ["strict-transport-security"] = "max-age=31536000; includeSubDomains",
        ["content-security-policy"] = "default-src 'self'; script-src 'self' 'nonce-r4nd0m'; frame-ancestors 'none'",
        ["x-content-type-options"] = "nosniff",
        ["referrer-policy"] = "strict-origin-when-cross-origin",
        ["permissions-policy"] = "camera=(), microphone=()",
        ["cross-origin-opener-policy"] = "same-origin",
        ["cross-origin-resource-policy"] = "same-origin",
        ["server"] = "nginx",
    };

    private static RawResponse Raw(string url, int? status = 200, string body = "", Dictionary<string, string>? headers = null, IReadOnlyList<CookieFlags>? cookies = null) =>
        new(new Uri(url), status, headers ?? new Dictionary<string, string>(StringComparer.Ordinal), cookies ?? [], body, status is null ? "unreachable" : null);

    private static PageResult Home(Dictionary<string, string>? headers = null, string html = "<html><body>Hello</body></html>", string url = "https://www.example.com/") =>
        new(new Uri(url), 200, headers ?? GoodHeaders, [], html, null, null, null);

    private static SiteScan Scan(
        PageResult? home = null,
        RawResponse? https = null,
        RawResponse? http = null,
        IReadOnlyList<CorsProbe>? cors = null,
        RawResponse? options = null,
        RawResponse? trace = null,
        RawResponse? missing = null,
        Dictionary<string, RawResponse>? paths = null) =>
        new(
            Site,
            "example.com",
            home ?? Home(),
            https ?? Raw($"https://{Site}/"),
            http ?? Raw($"http://{Site}/", 301, headers: new Dictionary<string, string>(StringComparer.Ordinal) { ["location"] = $"https://{Site}/" }),
            cors ?? [],
            options,
            trace,
            missing ?? Raw($"https://{Site}{AppMisconfigScanner.MissingPath}", 404, "<html><title>Not found</title></html>"),
            paths ?? new Dictionary<string, RawResponse>(StringComparer.Ordinal));

    private static IReadOnlyList<string> Keys(SiteScan scan) => MisconfigRules.Evaluate(scan).Issues.Select(i => i.Key).ToList();

    [Fact]
    public void AppMisconfig_IsAVulnerabilityRadarSubModule()
    {
        ScanModules.SubModulesOf(ScanModules.VulnIntel).ShouldContain(ScanModules.AppMisconfig);
        ScanModules.ReferencePrefix(ScanModules.AppMisconfig).ShouldBe("VR-AM");
        MisconfigChecks.All.Select(c => c.Key).Distinct().Count().ShouldBe(MisconfigChecks.All.Count);
        ExposurePaths.All.Select(p => p.Path).Distinct().Count().ShouldBe(ExposurePaths.All.Count);
        MisconfigChecks.All.ShouldAllBe(c => c.Owasp.Contains(":2025", StringComparison.Ordinal) && c.Reference.StartsWith("https://", StringComparison.Ordinal));
    }

    [Fact]
    public void AWellConfiguredSite_HasNoFindings_AndEveryCheckRan()
    {
        var report = MisconfigRules.Evaluate(Scan());

        report.Issues.ShouldBeEmpty();
        report.Checked.ShouldContain(MisconfigChecks.HstsMissing.Key);
        report.Checked.ShouldContain(MisconfigChecks.CookieHttpOnly.Key);
        report.Checked.ShouldContain(MisconfigChecks.StackTrace.Key);
        report.Checked.ShouldContain(MisconfigChecks.NoRedirect.Key);
    }

    [Fact]
    public void MissingHeaders_BecomeOwnFindings_WithOwnSeverities()
    {
        var headers = new Dictionary<string, string>(GoodHeaders, StringComparer.Ordinal);
        headers.Remove("strict-transport-security");
        headers.Remove("permissions-policy");
        headers["server"] = "Apache/2.4.29 (Ubuntu)";

        var issues = MisconfigRules.Evaluate(Scan(Home(headers))).Issues;

        var hsts = issues.Single(i => i.Key == MisconfigChecks.HstsMissing.Key);
        hsts.Severity.ShouldBe(FindingSeverity.Medium);
        hsts.Check.Owasp.ShouldStartWith("A04:2025");
        hsts.Evidence.ShouldContain("Strict-Transport-Security: Absent");
        issues.Single(i => i.Key == MisconfigChecks.PermissionsPolicy.Key).Severity.ShouldBe(FindingSeverity.Low);
        issues.Single(i => i.Key == MisconfigChecks.ServerVersion.Key).Current.ShouldContain("Apache/2.4.29");
    }

    [Fact]
    public void SessionCookies_WithoutFlags_AreFound_AnalyticsAndCsrfCookiesAreNot()
    {
        var https = Raw($"https://{Site}/", cookies:
        [
            new CookieFlags("PHPSESSID", Secure: false, HttpOnly: false, SameSite: "None", Domain: "example.com", Persistent: false),
            new CookieFlags("_ga", Secure: false, HttpOnly: false, SameSite: null, Domain: null, Persistent: true),
            new CookieFlags("XSRF-TOKEN", Secure: true, HttpOnly: false, SameSite: "Lax", Domain: null, Persistent: false),
        ]);

        var issues = MisconfigRules.Evaluate(Scan(https: https)).Issues;

        issues.Select(i => i.Key).ShouldBe(
            [MisconfigChecks.CookieSecure.Key, MisconfigChecks.CookieHttpOnly.Key, MisconfigChecks.CookieSameSite.Key, MisconfigChecks.CookieDomain.Key],
            ignoreOrder: true);
        issues.ShouldAllBe(i => i.Current.Contains("PHPSESSID") && !i.Current.Contains("_ga") && !i.Current.Contains("XSRF"));
        issues.SelectMany(i => i.Evidence).ShouldAllBe(e => e.Contains("(value not stored)"));
    }

    [Fact]
    public void ASessionCookieSetOverPlainHttp_IsHigh()
    {
        var http = Raw($"http://{Site}/", 200, cookies: [new CookieFlags("JSESSIONID", false, true, null, null, false)]);

        var issue = MisconfigRules.Evaluate(Scan(http: http)).Issues.Single(i => i.Key == MisconfigChecks.CookieOverHttp.Key);

        issue.Severity.ShouldBe(FindingSeverity.High);
    }

    [Fact]
    public void CookieParser_KeepsNameAndFlags_NeverTheValue()
    {
        var cookie = SafeHttpProbe.ParseCookie("SESSIONID=s3cr3t-value; Path=/; Domain=.example.com; Secure; HttpOnly; SameSite=Strict")!;

        cookie.Name.ShouldBe("SESSIONID");
        cookie.Domain.ShouldBe("example.com");
        cookie.Secure.ShouldBeTrue();
        cookie.HttpOnly.ShouldBeTrue();
        cookie.SameSite.ShouldBe("Strict");
        cookie.ToString().ShouldNotContain("s3cr3t");
    }

    private static List<CorsProbe> Cors(Func<string, string, Dictionary<string, string>> answer) =>
        MisconfigRules.CorsOrigins(Site, "example.com")
            .Select(o => new CorsProbe(o.Kind, o.Origin, Raw($"https://{Site}/", 200, headers: answer(o.Kind, o.Origin))))
            .ToList();

    [Fact]
    public void Cors_ReflectingAnyOriginWithCredentials_IsHigh()
    {
        var cors = Cors((_, origin) => new(StringComparer.Ordinal)
        {
            ["access-control-allow-origin"] = origin,
            ["access-control-allow-credentials"] = "true",
        });

        var issue = MisconfigRules.Evaluate(Scan(cors: cors)).Issues.Single(i => i.Check.Category == MisconfigChecks.Cors);

        issue.Check.ShouldBe(MisconfigChecks.CorsCredentials);
        issue.Severity.ShouldBe(FindingSeverity.High);
        issue.Check.Owasp.ShouldStartWith("A01:2025");
    }

    [Fact]
    public void Cors_AcceptingOnlyALookAlike_IsWeakValidation_AndAFixedAllowListIsFine()
    {
        var weak = Cors((kind, origin) => kind == "suffix"
            ? new(StringComparer.Ordinal) { ["access-control-allow-origin"] = origin }
            : new(StringComparer.Ordinal) { ["access-control-allow-origin"] = "https://www.example.com" });
        Keys(Scan(cors: weak)).ShouldBe([MisconfigChecks.CorsValidation.Key]);

        var fixedList = Cors((_, _) => new(StringComparer.Ordinal) { ["access-control-allow-origin"] = "https://www.example.com" });
        Keys(Scan(cors: fixedList)).ShouldBeEmpty();

        var publicData = Cors((_, _) => new(StringComparer.Ordinal) { ["access-control-allow-origin"] = "*" });
        Keys(Scan(cors: publicData)).ShouldBeEmpty();
    }

    [Fact]
    public void ExposedFiles_NeedTheirSignature_ASoft404HomePageIsNoFinding()
    {
        var soft404 = "<!doctype html><html><head><title>Home</title></head><body>Welcome</body></html>";
        var paths = ExposurePaths.All.ToDictionary(p => p.Path, p => Raw($"https://{Site}{p.Path}", 200, soft404, new(StringComparer.Ordinal) { ["content-type"] = "text/html" }), StringComparer.Ordinal);

        var report = MisconfigRules.Evaluate(Scan(paths: paths));

        report.Issues.ShouldBeEmpty();
        report.Checked.ShouldContain($"{MisconfigChecks.EnvFile.Key}:/.env");
    }

    [Fact]
    public void AnEnvFileWithPasswords_IsCritical_AndItsValuesAreNotStored()
    {
        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal)
        {
            ["/.env"] = Raw($"https://{Site}/.env", 200, "APP_ENV=production\nDB_HOST=10.0.0.5\nDB_PASSWORD=Sup3rS3cret!\n", new(StringComparer.Ordinal) { ["content-type"] = "text/plain" }),
            ["/.git/HEAD"] = Raw($"https://{Site}/.git/HEAD", 200, "ref: refs/heads/main\n"),
        };

        var issues = MisconfigRules.Evaluate(Scan(paths: paths)).Issues;

        var env = issues.Single(i => i.Key == "env_file:/.env");
        env.Severity.ShouldBe(FindingSeverity.Critical);
        string.Join(' ', env.Evidence).ShouldNotContain("Sup3rS3cret");
        issues.Single(i => i.Key == "version_control:/.git/HEAD").Severity.ShouldBe(FindingSeverity.High);
    }

    [Fact]
    public void ADatabaseDump_IsCritical()
    {
        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal)
        {
            ["/backup.sql"] = Raw($"https://{Site}/backup.sql", 200, "-- MySQL dump 10.13\nCREATE TABLE `users` (\n  `id` int\n);\n"),
        };

        MisconfigRules.Evaluate(Scan(paths: paths)).Issues.Single().Severity.ShouldBe(FindingSeverity.Critical);
    }

    [Fact]
    public void TheErrorPage_RevealsStackTracesDebugModeAndInternalAddresses()
    {
        var missing = Raw($"https://{Site}{AppMisconfigScanner.MissingPath}", 500,
            "<h1>Whoops! There was an error.</h1>Traceback (most recent call last):\n  File \"app.py\"\nupstream 192.168.10.4:8080");

        var keys = Keys(Scan(missing: missing));

        keys.ShouldContain(MisconfigChecks.DebugMode.Key);
        keys.ShouldContain(MisconfigChecks.StackTrace.Key);
        keys.ShouldContain(MisconfigChecks.InternalIp.Key);
        MisconfigChecks.StackTrace.Owasp.ShouldStartWith("A10:2025");
    }

    [Fact]
    public void TraceEchoAndAdvertisedWriteMethods_AreFound()
    {
        var trace = Raw($"https://{Site}/", 200, "TRACE / HTTP/1.1\r\nHost: www.example.com\r\n");
        var options = Raw($"https://{Site}/", 200, headers: new(StringComparer.Ordinal) { ["allow"] = "GET, HEAD, POST, PUT, DELETE, OPTIONS" });

        var issues = MisconfigRules.Evaluate(Scan(trace: trace, options: options)).Issues;

        issues.Single(i => i.Key == MisconfigChecks.Trace.Key).Severity.ShouldBe(FindingSeverity.Low);
        issues.Single(i => i.Key == MisconfigChecks.Methods.Key).Current.ShouldContain("PUT, DELETE");
    }

    [Fact]
    public void HttpsEnforcement_NoRedirect_InsecureFormAndMixedContent()
    {
        var html = """<form action="http://pay.example.com/login"><input type="password"></form><script src="http://cdn.example.net/app.js"></script>""";
        var http = Raw($"http://{Site}/", 200, "<html>plain</html>");

        var keys = Keys(Scan(home: Home(html: html), http: http));

        keys.ShouldContain(MisconfigChecks.NoRedirect.Key);
        keys.ShouldContain(MisconfigChecks.InsecureForm.Key);
        keys.ShouldContain(MisconfigChecks.MixedContent.Key);
    }

    [Fact]
    public void ALoginPageOverPlainHttp_IsHigh_AndAnHttpOnlySite_HasNoHttps()
    {
        var http = Raw($"http://{Site}/", 200, """<form><input type="password" name="pw"></form>""");
        var https = Raw($"https://{Site}/", null);
        var home = Home(url: $"http://{Site}/");

        var issues = MisconfigRules.Evaluate(Scan(home: home, https: https, http: http)).Issues;

        issues.Single(i => i.Key == MisconfigChecks.SensitiveOverHttp.Key).Severity.ShouldBe(FindingSeverity.High);
        issues.ShouldContain(i => i.Key == MisconfigChecks.NoHttps.Key);
        issues.ShouldNotContain(i => i.Key == MisconfigChecks.HstsMissing.Key); // a plain-HTTP site is HTTPS Enforcement's finding
    }

    [Fact]
    public void ASecretInThePage_IsMasked()
    {
        var home = Home(html: $"<script>var key = '{FakeAwsKey}';</script>");

        var issue = MisconfigRules.Evaluate(Scan(home: home)).Issues.Single(i => i.Key == MisconfigChecks.Secrets.Key);

        issue.Severity.ShouldBe(FindingSeverity.High);
        string.Join(' ', issue.Evidence).ShouldNotContain("IOSFODNN7EXAMPLE");
        issue.Current.ShouldContain("AWS access key");
    }

    [Fact]
    public void Outcomes_CarryTheRowDetails()
    {
        var headers = new Dictionary<string, string>(GoodHeaders, StringComparer.Ordinal);
        headers.Remove("strict-transport-security");

        var outcome = MisconfigRules.Outcomes(Site, MisconfigRules.Evaluate(Scan(Home(headers)))).Single();

        outcome.Title.ShouldBe($"Missing HSTS on {Site}");
        outcome.Evidence.Columns["finding"].Text.ShouldBe("Missing HSTS");
        outcome.Evidence.Columns["category"].Text.ShouldBe(MisconfigChecks.SecurityHeaders);
        outcome.Evidence.Detail.Url.ShouldBe($"https://{Site}/");
        outcome.Evidence.Detail.Reference.ShouldStartWith("https://cheatsheetseries.owasp.org/");
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(504)]
    public void ARateLimitedOrGatewayAnswer_IsNotChecked_SoAnOpenFindingStays(int status)
    {
        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal) { ["/.env"] = Raw($"https://{Site}/.env", status, "Too many requests") };
        var missing = Raw($"https://{Site}{AppMisconfigScanner.MissingPath}", status);

        var report = MisconfigRules.Evaluate(Scan(missing: missing, paths: paths, trace: Raw($"https://{Site}/", status)));

        report.Checked.ShouldNotContain("env_file:/.env");
        report.Checked.ShouldNotContain(MisconfigChecks.StackTrace.Key);
        report.Checked.ShouldNotContain(MisconfigChecks.Trace.Key);
    }

    [Fact]
    public void NewFiles_AreRecognisedByTheirContent()
    {
        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal)
        {
            ["/.htpasswd"] = Raw($"https://{Site}/.htpasswd", 200, "admin:$apr1$x8Yq1$abcdefghijklmnopqrstu/\n"),
            ["/.aws/credentials"] = Raw($"https://{Site}/.aws/credentials", 200, "[default]\naws_access_key_id = " + FakeAwsKey + "\n"),
            ["/.git/index"] = Raw($"https://{Site}/.git/index", 200, "DIRC\0\0\0\u0002"),
            ["/.htaccess"] = Raw($"https://{Site}/.htaccess", 200, "RewriteEngine On\nRewriteRule ^ index.php [L]\n"),
            ["/access.log"] = Raw($"https://{Site}/access.log", 200,
                "1.2.3.4 - - [19/Dec/2026:10:15:02 +0000] \"GET / HTTP/1.1\" 200 512\n5.6.7.8 - - [19/Dec/2026:10:15:03 +0000] \"GET /login HTTP/1.1\" 200 99\n"),
        };

        var issues = MisconfigRules.Evaluate(Scan(paths: paths)).Issues;

        issues.Single(i => i.Key == "config_file:/.htpasswd").Severity.ShouldBe(FindingSeverity.Critical);
        issues.Single(i => i.Key == "config_file:/.aws/credentials").Severity.ShouldBe(FindingSeverity.Critical);
        issues.Single(i => i.Key == "version_control:/.git/index").Severity.ShouldBe(FindingSeverity.High);
        issues.Single(i => i.Key == "config_file:/.htaccess").Severity.ShouldBe(FindingSeverity.Medium);
        issues.ShouldContain(i => i.Key == "log_file:/access.log");
    }

    [Fact]
    public void BackupsNamedAfterTheSite_AreAskedFor_AndFound()
    {
        var named = ExposurePaths.SiteNamed("www.hdfc.bank.in", "hdfc.bank.in").Select(p => p.Path).ToList();
        named.ShouldContain("/hdfc.zip");
        named.ShouldContain("/hdfc.bank.in.sql");
        named.ShouldContain("/www.hdfc.bank.in.zip");
        ExposurePaths.SiteNamed("x.example.com", "example.com").Select(p => p.Path).ShouldContain("/example.tar.gz");

        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal) { ["/example.zip"] = Raw($"https://{Site}/example.zip", 200, "PK\u0003\u0004rest") };
        MisconfigRules.Evaluate(Scan(paths: paths)).Issues.Single().Key.ShouldBe("backup_file:/example.zip");
    }

    [Fact]
    public void ALoginPageOverHttp_IsFound_OnTheRedirectTargetOrLoginAddress()
    {
        var root = Raw($"http://{Site}/", 302, headers: new(StringComparer.Ordinal) { ["location"] = "/home" });
        var landing = Raw($"http://{Site}/login", 200, """<form><input type="password"></form>""");

        var issue = MisconfigRules.Evaluate(Scan(http: root) with { HttpPages = [landing] }).Issues.Single(i => i.Key == MisconfigChecks.SensitiveOverHttp.Key);

        issue.Url.ShouldBe($"http://{Site}/login");
    }

    [Fact]
    public void SessionCookiesOfTheLoginPage_AreChecked()
    {
        var login = Raw($"https://{Site}/login", 200, cookies: [new CookieFlags("laravel_session", Secure: true, HttpOnly: false, SameSite: "Lax", Domain: null, Persistent: false)]);

        var keys = Keys(Scan() with { HttpsPages = [login] });

        keys.ShouldBe([MisconfigChecks.CookieHttpOnly.Key]);
    }

    [Fact]
    public void Cors_OnAnApiAddress_IsFound()
    {
        var root = Cors((_, _) => new(StringComparer.Ordinal));
        var api = MisconfigRules.CorsOrigins(Site, "example.com")
            .Select(o => new CorsProbe(o.Kind, o.Origin, Raw($"https://{Site}/api/", 200, headers: new(StringComparer.Ordinal)
            {
                ["access-control-allow-origin"] = o.Origin,
                ["access-control-allow-credentials"] = "true",
            })))
            .ToList();

        var issue = MisconfigRules.Evaluate(Scan(cors: [.. root, .. api])).Issues.Single();

        issue.Key.ShouldBe(MisconfigChecks.CorsCredentials.Key);
        issue.Url.ShouldBe($"https://{Site}/api/");
        issue.Current.ShouldStartWith("/api/ accepts any origin");
    }

    [Fact]
    public void Cors_TrustingTheSitesOwnHttpOrigin_CountsOnlyWithCredentials()
    {
        static Dictionary<string, string> Answer(string kind, string origin, bool credentials) => kind == "http"
            ? new(StringComparer.Ordinal) { ["access-control-allow-origin"] = origin, ["access-control-allow-credentials"] = credentials ? "true" : "false" }
            : new(StringComparer.Ordinal);

        Keys(Scan(cors: Cors((k, o) => Answer(k, o, credentials: false)))).ShouldBeEmpty();
        Keys(Scan(cors: Cors((k, o) => Answer(k, o, credentials: true)))).ShouldBe([MisconfigChecks.CorsValidation.Key]);
    }

    [Fact]
    public void ASecretInTheSitesOwnScript_IsFoundAndMasked()
    {
        var script = Raw($"https://{Site}/static/app.js", 200, $"const cfg = {{ stripe: '{FakeStripeKey}' }};");

        var issue = MisconfigRules.Evaluate(Scan() with { Scripts = [script] }).Issues.Single();

        issue.Url.ShouldBe($"https://{Site}/static/app.js");
        string.Join(' ', issue.Evidence).ShouldNotContain("abcdefghij");
    }

    [Fact]
    public void ScriptSources_AreTheSitesOwnScriptsOnly()
    {
        var html = """<script src="/js/app.js"></script><script src="https://cdn.other.net/x.js"></script><script src="//www.example.com/js/b.js?v=1"></script>""";

        var sources = MisconfigRules.ScriptSources(Home(html: html), Site).Select(u => u.PathAndQuery).ToList();

        sources.ShouldBe(["/js/app.js", "/js/b.js?v=1"]);
    }

    [Fact]
    public void AHomePageThatIsADirectoryListing_IsFound()
    {
        var issue = MisconfigRules.Evaluate(Scan(Home(html: "<html><head><title>Index of /</title></head><body><h1>Index of /</h1></body></html>"))).Issues
            .Single(i => i.Key == MisconfigRules.RootListingKey);

        issue.Check.ShouldBe(MisconfigChecks.DirectoryListing);
    }

    [Fact]
    public void FrameworkVersionHeaders_AreTechnologyVersionDisclosure()
    {
        var headers = new Dictionary<string, string>(GoodHeaders, StringComparer.Ordinal) { ["x-aspnet-version"] = "4.0.30319", ["x-generator"] = "Drupal" };

        var issue = MisconfigRules.Evaluate(Scan(Home(headers))).Issues.Single();

        issue.Key.ShouldBe(MisconfigChecks.TechnologyVersion.Key);
        issue.Evidence.ShouldBe(["x-aspnet-version: 4.0.30319"]);
    }

    [Fact]
    public void TheInvalidCharacterErrorPage_IsCheckedToo()
    {
        var bad = Raw($"https://{Site}/%ff", 500, "System.ArgumentException\n   at App.Controllers.Home.Index() in C:\\src\\Home.cs:line 42");

        var issue = MisconfigRules.Evaluate(Scan() with { BadInput = bad }).Issues.Single();

        issue.Key.ShouldBe(MisconfigChecks.StackTrace.Key);
        issue.Evidence[0].ShouldStartWith("GET /%ff → 500");
    }
}
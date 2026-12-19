using System.Globalization;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;

/// <summary>One CORS request: which test it was (arbitrary, null, prefix, suffix), the Origin sent and the answer.</summary>
internal sealed record CorsProbe(string Kind, string Origin, RawResponse Response);

/// <summary>
/// Everything the scanner read from one site. <paramref name="Home"/>: the home page (HTTPS first, same-site redirects
/// followed), as Header Health reads it. <paramref name="HttpsRoot"/> / <paramref name="HttpRoot"/>: "/" over each scheme,
/// not followed (cookies and the HTTP redirect). <paramref name="Missing"/>: an address that cannot exist (the site's
/// error page). <paramref name="Paths"/>: the answer to each <see cref="ExposurePaths"/> address.
/// </summary>
internal sealed record SiteScan(
    string Site,
    string RootDomain,
    PageResult Home,
    RawResponse HttpsRoot,
    RawResponse HttpRoot,
    IReadOnlyList<CorsProbe> Cors,
    RawResponse? Options,
    RawResponse? Trace,
    RawResponse? Missing,
    IReadOnlyDictionary<string, RawResponse> Paths)
{
    /// <summary>More HTTPS pages: the same-site redirects of "/" and "/login" (their cookies).</summary>
    public IReadOnlyList<RawResponse> HttpsPages { get; init; } = [];

    /// <summary>More plain-HTTP pages: the same-site HTTP redirects of "/" and "/login" (login forms and cookies over HTTP).</summary>
    public IReadOnlyList<RawResponse> HttpPages { get; init; } = [];

    /// <summary>The site's own scripts loaded by the home page (secrets written into JavaScript).</summary>
    public IReadOnlyList<RawResponse> Scripts { get; init; } = [];

    /// <summary>The answer to an address with an invalid character ("/%ff"): a second error page.</summary>
    public RawResponse? BadInput { get; init; }
}

/// <summary>One misconfiguration found on a site. <paramref name="Key"/>: the check's key, plus ":/path" for a file.</summary>
internal sealed record MisconfigIssue(
    string Key,
    MisconfigCheck Check,
    FindingSeverity Severity,
    string Url,
    string Current,
    IReadOnlyList<string> Evidence,
    string Impact,
    string Recommendation);

/// <summary>The result for one site: the issues, and the keys that were really checked (only those may resolve).</summary>
internal sealed record SiteReport(IReadOnlyList<MisconfigIssue> Issues, IReadOnlySet<string> Checked);

/// <summary>The row details (Affected URL, OWASP classification, current configuration, risk, recommendation, evidence, reference).</summary>
internal sealed record MisconfigDetail(
    string Category,
    string Url,
    string Owasp,
    string Current,
    string Impact,
    string Recommendation,
    IReadOnlyList<string> Evidence,
    string Reference);

/// <summary>Stored evidence: the usual table columns and groups, plus the row details.</summary>
internal sealed record MisconfigEvidence(
    string Summary,
    string? Grade,
    IReadOnlyDictionary<string, CellValue> Columns,
    IReadOnlyList<EvidenceCard> Checks,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Facets,
    MisconfigDetail Detail);

internal sealed record MisconfigOutcome(string Key, string Title, RuleResult Rule, MisconfigEvidence Evidence);

/// <summary>
/// App Misconfiguration rules (Vulnerability Radar), phase 1: Security Headers (Header Health's value checks), Cookie
/// Security, CORS, File &amp; Directory Exposure, Information Disclosure, HTTP Methods, Debug &amp; Default Configuration and
/// HTTPS Enforcement. Every rule needs proof in the answer itself (a header value, a file signature, an echoed origin);
/// anything that cannot be proven from outside without changing data is left out. Values of cookies and secrets are
/// never stored – only names, flags and a masked start.
/// </summary>
internal static partial class MisconfigRules
{
    /// <summary>Names of session and login cookies (analytics and preference cookies carry no access and are left out).</summary>
    [GeneratedRegex(@"(sess|sid$|^sid|token|auth|jwt|login|remember|jsessionid|phpsessid|asp\.net_sessionid|aspxauth|connect\.sid|laravel_session|ci_session|wordpress_logged_in)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex SessionCookieRegex();

    [GeneratedRegex(@"\b(10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3})\b", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex PrivateIpRegex();

    [GeneratedRegex(@"(Traceback \(most recent call last\)|\bat [\w$.]+\([\w$]+\.java:\d+\)|Exception in thread ""|^\s+at [\w.]+\.[\w<>]+\(.*\) in .+:line \d+|Stack trace:\s*<br|#0 /[\w/.-]+\.php\(\d+\)|\.rb:\d+:in `)", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex StackTraceRegex();

    [GeneratedRegex(@"(SQLSTATE\[\w+\]|You have an error in your SQL syntax|\bORA-\d{5}\b|Microsoft OLE DB Provider|Unclosed quotation mark after the character string|pg_query\(\)|Warning</b>:\s+mysqli?_|PDOException|\bon line <b>\d+</b>)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex VerboseErrorRegex();

    [GeneratedRegex(@"(AKIA[0-9A-Z]{16}|-----BEGIN (?:RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----|xox[baprs]-[0-9A-Za-z-]{10,}|ghp_[0-9A-Za-z]{36}|sk_live_[0-9A-Za-z]{24,})", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex SecretRegex();

    [GeneratedRegex("""<form\b[^>]{0,500}?\baction\s*=\s*["']?http://""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex InsecureFormRegex();

    [GeneratedRegex("""<(script|iframe)\b[^>]{0,500}?\bsrc\s*=\s*["']?(http://[^\s"'>]{1,200})|<link\b[^>]{0,500}?\bhref\s*=\s*["']?(http://[^\s"'>]{1,200})[^>]{0,300}?\brel\s*=\s*["']?stylesheet|<link\b[^>]{0,300}?\brel\s*=\s*["']?stylesheet[^>]{0,300}?\bhref\s*=\s*["']?(http://[^\s"'>]{1,200})""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MixedContentRegex();

    [GeneratedRegex("""<input\b[^>]{0,300}?\btype\s*=\s*["']?password""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex PasswordFieldRegex();

    /// <summary>Debug error pages of common frameworks (seen on the site's error page).</summary>
    private static readonly (string Marker, string Framework)[] DebugPages =
    [
        ("<code>DEBUG = True</code>", "Django"),
        ("Whoops! There was an error.", "Laravel (Whoops)"),
        ("Ignition", "Laravel (Ignition)"),
        ("Werkzeug Debugger", "Flask / Werkzeug"),
        ("Action Controller: Exception caught", "Ruby on Rails"),
        ("Rails.root:", "Ruby on Rails"),
        ("<!-- Symfony Exception", "Symfony"),
        ("sf-toolbar", "Symfony"),
        ("Version Information:</b>&nbsp;Microsoft .NET Framework", "ASP.NET"),
        ("Detailed Error Information", "IIS (detailed errors)"),
    ];

    /// <summary>Default pages of web servers and platforms (seen on the home page).</summary>
    private static readonly (string Marker, string Product)[] DefaultPages =
    [
        ("<title>Welcome to nginx!</title>", "nginx"),
        ("Apache2 Ubuntu Default Page", "Apache (Ubuntu)"),
        ("Apache2 Debian Default Page", "Apache (Debian)"),
        ("Test Page for the Apache HTTP Server", "Apache"),
        ("<title>IIS Windows Server</title>", "IIS"),
        ("<title>IIS7</title>", "IIS"),
        ("If you're seeing this, you've successfully installed Tomcat", "Apache Tomcat"),
        ("Welcome to CentOS", "CentOS web server"),
        ("<h1>It works!</h1>", "Apache"),
    ];

    private static readonly string[] WriteMethods = ["PUT", "DELETE", "PATCH", "PROPFIND", "PROPPATCH", "MKCOL", "MOVE", "COPY"];

    /// <summary>Headers that name a framework version (besides Server and X-Powered-By, which Header Health reads).</summary>
    private static readonly string[] VersionHeaders = ["x-aspnet-version", "x-aspnetmvc-version", "x-generator"];

    /// <summary>API addresses whose CORS answer is checked too (CORS is usually set on the API, not the home page).</summary>
    public static readonly IReadOnlyList<string> ApiPaths = ["/api/", "/api/v1/", "/graphql"];

    /// <summary>Key of a directory listing shown as the home page itself.</summary>
    public const string RootListingKey = "directory_listing:/";

    [GeneratedRegex("""<script\b[^>]{0,300}?\bsrc\s*=\s*["']([^"'\s>]{1,300})""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex ScriptSourceRegex();

    /// <summary>
    /// A real answer of the site. "Too many requests" and gateway errors (429, 502, 503, 504) say nothing about the site's
    /// configuration – often the scanner was slowed down by a WAF – so a check answered that way counts as not checked
    /// and its earlier finding stays open.
    /// </summary>
    internal static bool Answered(RawResponse? response) =>
        response is { Status: { } status } && status is not (429 or 502 or 503 or 504);

    /// <summary>The site's own scripts the home page loads (same host only), at most <paramref name="max"/>.</summary>
    public static IReadOnlyList<Uri> ScriptSources(PageResult home, string site, int max = 5)
    {
        ArgumentNullException.ThrowIfNull(home);
        if (home.Url is not { } baseUrl || string.IsNullOrEmpty(home.Html))
        {
            return [];
        }

        return AllMatches(ScriptSourceRegex(), home.Html)
            .Select(m => Uri.TryCreate(baseUrl, System.Net.WebUtility.HtmlDecode(m.Groups[1].Value), out var url) ? url : null)
            .OfType<Uri>()
            .Where(u => (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) && string.Equals(u.Host, site, StringComparison.OrdinalIgnoreCase)
                && u.PathAndQuery.StartsWith('/') && !u.PathAndQuery.StartsWith("//", StringComparison.Ordinal))
            .DistinctBy(u => u.PathAndQuery, StringComparer.Ordinal)
            .Take(max)
            .ToList();
    }

    public static SiteReport Evaluate(SiteScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var issues = new List<MisconfigIssue>();
        var checkedKeys = new HashSet<string>(StringComparer.Ordinal);
        var homeUrl = scan.Home.Url?.ToString() ?? $"https://{scan.Site}/";

        CheckHeaders(scan, homeUrl, issues, checkedKeys);
        CheckCookies(scan, issues, checkedKeys);
        CheckCors(scan, issues, checkedKeys);
        CheckPaths(scan, issues, checkedKeys);
        CheckErrorPage(scan, issues, checkedKeys);
        CheckHomePage(scan, homeUrl, issues, checkedKeys);
        CheckMethods(scan, issues, checkedKeys);
        CheckHttps(scan, issues, checkedKeys);
        return new SiteReport(issues, checkedKeys);
    }

    /// <summary>The findings to write: one per issue.</summary>
    public static IReadOnlyList<MisconfigOutcome> Outcomes(string site, SiteReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Issues.Select(issue =>
        {
            var check = issue.Check;
            var tone = issue.Severity >= FindingSeverity.High ? Tone.Bad : issue.Severity == FindingSeverity.Medium ? Tone.Warn : Tone.Neutral;
            var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                ["finding"] = new(check.Title, tone),
                ["category"] = new(check.Category, Tone.Neutral),
                ["url"] = new(issue.Url, Tone.Neutral),
            };
            var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["category"] = [check.Category],
                ["finding"] = [check.Title],
                ["site"] = [site],
                ["owasp"] = [check.Owasp],
            };
            var detail = new MisconfigDetail(check.Category, issue.Url, check.Owasp, issue.Current, issue.Impact, issue.Recommendation, issue.Evidence, check.Reference);
            var card = new EvidenceCard(check.Title, check.Category, tone, [.. issue.Evidence], [], issue.Recommendation);
            var evidence = new MisconfigEvidence(check.Title, null, columns, [card], facets, detail);
            return new MisconfigOutcome(issue.Key, $"{check.Title} on {site}", new RuleResult(issue.Severity, issue.Current), evidence);
        }).ToList();
    }

    // ── Security Headers and the two disclosing headers (Header Health's value checks) ──────────
    private static void CheckHeaders(SiteScan scan, string url, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        var report = HeaderRules.Evaluate(scan.Site, scan.Home);
        if (!report.Evaluated)
        {
            return; // unreachable, blocked or an error page: the headers are not the site's own
        }

        var https = scan.Home.Url?.Scheme == Uri.UriSchemeHttps;
        foreach (var check in new[]
        {
            MisconfigChecks.CspMissing, MisconfigChecks.CspWeak, MisconfigChecks.Clickjacking, MisconfigChecks.NoSniff,
            MisconfigChecks.ReferrerMissing, MisconfigChecks.ReferrerWeak, MisconfigChecks.PermissionsPolicy, MisconfigChecks.OpenerPolicy,
            MisconfigChecks.ResourcePolicy, MisconfigChecks.ServerVersion, MisconfigChecks.TechnologyVersion,
        })
        {
            checkedKeys.Add(check.Key);
        }

        if (https)
        {
            checkedKeys.Add(MisconfigChecks.HstsMissing.Key);
            checkedKeys.Add(MisconfigChecks.HstsWeak.Key);
        }

        foreach (var issue in report.Issues)
        {
            var missing = issue.Check == HeaderRules.Missing;
            MisconfigCheck? check = issue.Key switch
            {
                "strict_transport_security" when !https => null, // a plain-HTTP site is HTTPS Enforcement's finding
                "strict_transport_security" => missing ? MisconfigChecks.HstsMissing : MisconfigChecks.HstsWeak,
                "content_security_policy" => missing ? MisconfigChecks.CspMissing : MisconfigChecks.CspWeak,
                "x_frame_options" => MisconfigChecks.Clickjacking,
                "x_content_type_options" => MisconfigChecks.NoSniff,
                "referrer_policy" => missing ? MisconfigChecks.ReferrerMissing : MisconfigChecks.ReferrerWeak,
                "permissions_policy" => MisconfigChecks.PermissionsPolicy,
                "cross_origin_opener_policy" => MisconfigChecks.OpenerPolicy,
                "cross_origin_resource_policy" => MisconfigChecks.ResourcePolicy,
                "server" => MisconfigChecks.ServerVersion,
                "x_powered_by" => MisconfigChecks.TechnologyVersion,
                _ => null,
            };
            if (check is null)
            {
                continue;
            }

            // Referrer-Policy "no-referrer-when-downgrade" is a smaller leak than "unsafe-url": keep the rule's own level there.
            var severity = check == MisconfigChecks.ReferrerWeak ? issue.Severity : check.Severity;
            var current = issue.Observed is null ? $"{issue.Name} header missing" : $"{issue.Name}: {issue.Observed}";
            issues.Add(new MisconfigIssue(check.Key, check, severity, url, current,
                [$"{issue.Name}: {issue.Observed ?? "Absent"}"], issue.Impact, issue.Recommendation));
        }

        // Framework versions in other headers (X-AspNet-Version, X-AspNetMvc-Version, X-Generator): one finding with X-Powered-By.
        var versions = VersionHeaders
            .Select(name => scan.Home.Headers.TryGetValue(name, out var value) && value.Any(char.IsAsciiDigit) ? $"{name}: {value}" : null)
            .OfType<string>()
            .ToList();
        if (versions.Count > 0)
        {
            var tech = MisconfigChecks.TechnologyVersion;
            var index = issues.FindIndex(i => i.Key == tech.Key);
            if (index >= 0)
            {
                var earlier = issues[index];
                issues[index] = earlier with { Evidence = [.. earlier.Evidence, .. versions] };
            }
            else
            {
                issues.Add(new MisconfigIssue(tech.Key, tech, tech.Severity, url, string.Join("; ", versions), versions, tech.Impact, tech.Recommendation));
            }
        }
    }

    // ── Cookie Security ─────────────────────────────────────────────────────────────
    internal static bool IsSessionCookie(string name)
    {
        // CSRF cookies (XSRF-TOKEN …) must be readable by the page's scripts, so they are not session cookies here.
        if (name.Contains("csrf", StringComparison.OrdinalIgnoreCase) || name.Contains("xsrf", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            return SessionCookieRegex().IsMatch(name);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static string Describe(CookieFlags cookie)
    {
        var flags = new List<string> { "path=…" };
        if (cookie.Domain is { } domain)
        {
            flags.Add($"Domain={domain}");
        }

        if (cookie.Secure)
        {
            flags.Add("Secure");
        }

        if (cookie.HttpOnly)
        {
            flags.Add("HttpOnly");
        }

        if (cookie.SameSite is { } sameSite)
        {
            flags.Add($"SameSite={sameSite}");
        }

        return $"Set-Cookie: {cookie.Name}=(value not stored); {string.Join("; ", flags.Skip(1))}".TrimEnd(' ', ';');
    }

    private static void CheckCookies(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        var httpsUrl = $"https://{scan.Site}/";
        if (Answered(scan.HttpsRoot))
        {
            checkedKeys.UnionWith([MisconfigChecks.CookieSecure.Key, MisconfigChecks.CookieHttpOnly.Key, MisconfigChecks.CookieSameSite.Key, MisconfigChecks.CookieDomain.Key]);
            var cookies = scan.HttpsPages.Where(Answered).Prepend(scan.HttpsRoot)
                .SelectMany(r => r.Cookies)
                .Where(c => IsSessionCookie(c.Name))
                .DistinctBy(c => c.Name, StringComparer.Ordinal)
                .ToList();
            AddCookieIssue(issues, MisconfigChecks.CookieSecure, httpsUrl, cookies.Where(c => !c.Secure).ToList(), "without the Secure flag");
            AddCookieIssue(issues, MisconfigChecks.CookieHttpOnly, httpsUrl, cookies.Where(c => !c.HttpOnly).ToList(), "without the HttpOnly flag");
            AddCookieIssue(issues, MisconfigChecks.CookieSameSite, httpsUrl,
                cookies.Where(c => string.Equals(c.SameSite, "None", StringComparison.OrdinalIgnoreCase)).ToList(), "with SameSite=None");
            AddCookieIssue(issues, MisconfigChecks.CookieDomain, httpsUrl,
                cookies.Where(c => c.Domain is { } d && d != scan.Site && scan.Site.EndsWith("." + d, StringComparison.Ordinal)).ToList(),
                "shared with every subdomain (Domain attribute)");
        }

        if (Answered(scan.HttpRoot))
        {
            checkedKeys.Add(MisconfigChecks.CookieOverHttp.Key);
            var plain = scan.HttpPages.Where(Answered).Prepend(scan.HttpRoot).SelectMany(r => r.Cookies).Where(c => IsSessionCookie(c.Name)).DistinctBy(c => c.Name, StringComparer.Ordinal).ToList();
            AddCookieIssue(issues, MisconfigChecks.CookieOverHttp, $"http://{scan.Site}/", plain, "set in a plain-HTTP response");
        }
    }

    private static void AddCookieIssue(List<MisconfigIssue> issues, MisconfigCheck check, string url, IReadOnlyList<CookieFlags> cookies, string what)
    {
        if (cookies.Count == 0)
        {
            return;
        }

        var names = string.Join(", ", cookies.Select(c => c.Name));
        issues.Add(new MisconfigIssue(check.Key, check, check.Severity, url,
            $"Session cookie{(cookies.Count == 1 ? string.Empty : "s")} {names} {what}",
            cookies.Take(10).Select(Describe).ToList(), check.Impact, check.Recommendation));
    }

    // ── CORS ────────────────────────────────────────────────────────────────────
    /// <summary>The test origins: any site, "null" (sandboxed pages, files), and look-alikes that trick prefix or suffix checks.</summary>
    public static IReadOnlyList<(string Kind, string Origin)> CorsOrigins(string site, string rootDomain) =>
    [
        ("arbitrary", "https://cors-check.solvosky-scan.invalid"),
        ("null", "null"),
        ("suffix", $"https://{rootDomain}.cors-check.invalid"),
        ("prefix", $"https://corscheck{rootDomain}"),
        ("http", $"http://{site}"),
    ];

    /// <summary>
    /// CORS of "/" and of each API address that answered: per address, every test origin must have been answered. One
    /// finding per CORS check (the first address it is seen on). The site's own origin over plain HTTP counts only with
    /// credentials (an attacker on the network could then read logged-in answers); without them it exposes nothing.
    /// </summary>
    private static void CheckCors(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        var found = new Dictionary<string, MisconfigIssue>(StringComparer.Ordinal);
        foreach (var group in scan.Cors.GroupBy(p => p.Response.Url.AbsolutePath, StringComparer.Ordinal))
        {
            var probes = group.ToList();
            if (probes.Count < 2 || !probes.All(p => Answered(p.Response)))
            {
                continue; // an API address that did not exist was asked with one origin only
            }

            checkedKeys.UnionWith([MisconfigChecks.CorsCredentials.Key, MisconfigChecks.CorsValidation.Key, MisconfigChecks.CorsReflection.Key]);
            if (CorsIssue(scan, probes) is { } issue)
            {
                found.TryAdd(issue.Key, issue);
            }
        }

        issues.AddRange(found.Values);
    }

    private static MisconfigIssue? CorsIssue(SiteScan scan, List<CorsProbe> probes)
    {
        static bool Credentials(CorsProbe p) => string.Equals(p.Response.Header("access-control-allow-credentials"), "true", StringComparison.OrdinalIgnoreCase);
        var accepted = probes
            .Where(p => string.Equals(p.Response.Header("access-control-allow-origin"), p.Origin, StringComparison.OrdinalIgnoreCase))
            .Where(p => p.Kind != "http" || Credentials(p))
            .ToList();
        if (accepted.Count == 0)
        {
            return null;
        }

        var withCredentials = accepted.Where(p => p.Kind != "http" && Credentials(p)).ToList();
        var arbitrary = accepted.Any(p => p.Kind is "arbitrary");
        var check = withCredentials.Count > 0
            ? MisconfigChecks.CorsCredentials
            : !arbitrary && accepted.Any(p => p.Kind is "suffix" or "prefix" or "http")
                ? MisconfigChecks.CorsValidation
                : MisconfigChecks.CorsReflection;
        var shown = withCredentials.Count > 0 ? withCredentials : accepted;
        var url = probes[0].Response.Url;
        var evidence = new List<string>();
        foreach (var probe in shown)
        {
            evidence.Add($"GET {url.AbsolutePath} with Origin: {probe.Origin}");
            evidence.Add($"→ Access-Control-Allow-Origin: {probe.Response.Header("access-control-allow-origin")}");
            if (probe.Response.Header("access-control-allow-credentials") is { } credentials)
            {
                evidence.Add($"→ Access-Control-Allow-Credentials: {credentials}");
            }
        }

        var kinds = string.Join(", ", shown.Select(p => p.Kind switch
        {
            "arbitrary" => "any origin",
            "null" => "the null origin",
            "suffix" => "a look-alike ending in the domain",
            "http" => "the site's own origin over plain HTTP",
            _ => "a look-alike starting with the domain",
        }).Distinct(StringComparer.Ordinal));
        var current = shown.Any(Credentials)
            ? $"{url.AbsolutePath} accepts {kinds} with credentials (Access-Control-Allow-Credentials: true)"
            : $"{url.AbsolutePath} accepts {kinds} (the Origin header is reflected)";
        return new MisconfigIssue(check.Key, check, check.Severity, $"{url.Scheme}://{scan.Site}{url.AbsolutePath}", current, evidence, check.Impact, check.Recommendation);
    }

    // ── File & Directory Exposure, debug pages and sample applications ──────────────
    private static void CheckPaths(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        foreach (var path in ExposurePaths.ForSite(scan.Site, scan.RootDomain))
        {
            if (!scan.Paths.TryGetValue(path.Path, out var response) || !Answered(response))
            {
                continue;
            }

            var key = $"{path.Check.Key}:{path.Path}";
            checkedKeys.Add(key);
            if (!path.Matches(response))
            {
                continue;
            }

            var escalated = path.Escalate?.Invoke(response) ?? false;
            var severity = escalated ? path.EscalatedSeverity : path.Severity ?? path.Check.Severity;
            var evidence = new List<string>
            {
                $"GET {path.Path} → {response.Status!.Value.ToString(CultureInfo.InvariantCulture)} {response.Header("content-type") ?? string.Empty}".TrimEnd(),
                $"Content: {path.Found}",
            };
            if (escalated)
            {
                evidence.Add("Contains password, key or token settings (values not stored)");
            }

            issues.Add(new MisconfigIssue(key, path.Check, severity, response.Url.ToString(),
                $"{path.Path} is publicly readable ({path.Found})", evidence, path.Check.Impact, path.Check.Recommendation));
        }
    }

    // ── The site's error pages (a missing address and an invalid character): stack traces, database errors, debug mode, internal addresses ──
    private static void CheckErrorPage(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        var pages = new[] { scan.Missing, scan.BadInput }.Where(Answered).OfType<RawResponse>().ToList();
        if (pages.Count == 0)
        {
            return;
        }

        checkedKeys.UnionWith([MisconfigChecks.StackTrace.Key, MisconfigChecks.VerboseError.Key, MisconfigChecks.DebugMode.Key, MisconfigChecks.InternalIp.Key]);
        var found = new HashSet<string>(StringComparer.Ordinal);
        void Add(MisconfigCheck check, RawResponse page, string current, string detail)
        {
            if (found.Add(check.Key))
            {
                var answer = $"GET {page.Url.PathAndQuery} → {page.Status!.Value.ToString(CultureInfo.InvariantCulture)}";
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, page.Url.ToString(), current, [answer, detail], check.Impact, check.Recommendation));
            }
        }

        foreach (var page in pages)
        {
            var debug = DebugPages.FirstOrDefault(d => page.Body.Contains(d.Marker, StringComparison.Ordinal));
            if (debug.Framework is { } framework)
            {
                Add(MisconfigChecks.DebugMode, page, $"{framework} debug error page is shown", $"Page contains: {debug.Marker}");
            }

            if (FirstMatch(StackTraceRegex(), page.Body) is { } trace)
            {
                Add(MisconfigChecks.StackTrace, page, "The error page shows a stack trace", $"Stack trace: {Clip(trace)}");
            }

            if (FirstMatch(VerboseErrorRegex(), page.Body) is { } error)
            {
                Add(MisconfigChecks.VerboseError, page, "The error page shows a database or server error message", $"Error text: {Clip(error)}");
            }
        }

        // Private addresses in the headers of the home page and the error pages, or in an error page itself. Cookies are
        // never part of the headers read, and are skipped here too, so no cookie value can end up in the evidence.
        var url = pages[0].Url.ToString();
        var places = scan.HttpsRoot.Headers.Concat(pages.SelectMany(p => p.Headers))
            .Where(h => !string.Equals(h.Key, "set-cookie", StringComparison.OrdinalIgnoreCase))
            .Select(h => ($"{h.Key}: {h.Value}", "header"))
            .Concat(pages.Select(p => (p.Body, "error page")));
        foreach (var (text, place) in places)
        {
            if (FirstMatch(PrivateIpRegex(), text) is { } ip)
            {
                var check = MisconfigChecks.InternalIp;
                var shown = place == "header" ? Clip(text) : $"Error page contains {ip}";
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, url, $"Private address {ip} shown in the {place}", [shown], check.Impact, check.Recommendation));
                break;
            }
        }
    }

    // ── The home page: default pages, secrets, insecure forms and mixed content ──────
    private static void CheckHomePage(SiteScan scan, string url, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        if (scan.Home.Status is not (>= 200 and < 300) || scan.Home.RedirectsTo is not null)
        {
            return;
        }

        var html = scan.Home.Html;
        checkedKeys.UnionWith([MisconfigChecks.DefaultPage.Key, MisconfigChecks.Secrets.Key, RootListingKey]);
        var defaults = DefaultPages.FirstOrDefault(d => html.Contains(d.Marker, StringComparison.Ordinal));
        if (defaults.Product is { } product)
        {
            var check = MisconfigChecks.DefaultPage;
            issues.Add(new MisconfigIssue(check.Key, check, check.Severity, url, $"The home page is the {product} default page", [$"Page contains: {defaults.Marker}"], check.Impact, check.Recommendation));
        }

        if (ExposurePaths.IsListingText(html))
        {
            var check = MisconfigChecks.DirectoryListing;
            issues.Add(new MisconfigIssue(RootListingKey, check, check.Severity, url, "The home page is a directory listing of the web root",
                [$"GET {scan.Home.Url?.AbsolutePath ?? "/"} → {scan.Home.Status?.ToString(CultureInfo.InvariantCulture)}", "Page is an \"Index of /\" listing"], check.Impact, check.Recommendation));
        }

        // Secrets written into the page or into the site's own scripts (keys usually sit in the JavaScript).
        var sources = scan.Scripts.Where(s => Answered(s) && s.Status is >= 200 and < 300)
            .Select(s => (Text: s.Body, Url: s.Url.ToString(), Where: "a script of the site"))
            .Prepend((Text: html, Url: url, Where: "the page"));
        foreach (var (text, sourceUrl, where) in sources)
        {
            if (FirstMatch(SecretRegex(), text) is { } secret)
            {
                var check = MisconfigChecks.Secrets;
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, sourceUrl, $"{SecretKind(secret)} written into {where}",
                    [$"Found in {sourceUrl}", $"Found: {Mask(secret)} (masked)"], check.Impact, check.Recommendation));
                break;
            }
        }

        if (scan.Home.Url?.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        checkedKeys.UnionWith([MisconfigChecks.InsecureForm.Key, MisconfigChecks.MixedContent.Key]);
        if (FirstMatch(InsecureFormRegex(), html) is { } form)
        {
            var check = MisconfigChecks.InsecureForm;
            issues.Add(new MisconfigIssue(check.Key, check, check.Severity, url, "A form posts to a plain-HTTP address", [Clip(form)], check.Impact, check.Recommendation));
        }

        var mixed = AllMatches(MixedContentRegex(), html)
            .Select(m => m.Groups.Cast<Group>().Skip(2).FirstOrDefault(g => g.Success && g.Value.StartsWith("http://", StringComparison.OrdinalIgnoreCase))?.Value)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Take(10)
            .ToList();
        if (mixed.Count > 0)
        {
            var check = MisconfigChecks.MixedContent;
            issues.Add(new MisconfigIssue(check.Key, check, check.Severity, url,
                $"{mixed.Count.ToString(CultureInfo.InvariantCulture)} script, style or frame address{(mixed.Count == 1 ? string.Empty : "es")} loaded over HTTP",
                mixed.Select(m => $"Loads {m}").ToList(), check.Impact, check.Recommendation));
        }
    }

    // ── HTTP methods ────────────────────────────────────────────────────────────
    private static void CheckMethods(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        if (Answered(scan.Trace) && scan.Trace is { Status: { } traceStatus } trace)
        {
            checkedKeys.Add(MisconfigChecks.Trace.Key);
            if (traceStatus == 200 && trace.Body.StartsWith("TRACE /", StringComparison.Ordinal))
            {
                var check = MisconfigChecks.Trace;
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, trace.Url.ToString(), "TRACE requests are answered and echoed back",
                    ["TRACE / → 200", $"Echoed: {Clip(trace.Body.Split('\n')[0])}"], check.Impact, check.Recommendation));
            }
        }

        if (Answered(scan.Options) && scan.Options is { Status: { } optionsStatus } options)
        {
            checkedKeys.Add(MisconfigChecks.Methods.Key);
            var allow = options.Header("allow") ?? options.Header("public");
            if (optionsStatus is >= 200 and < 300 && allow is not null)
            {
                var advertised = allow.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(m => m.ToUpperInvariant())
                    .Where(m => WriteMethods.Contains(m, StringComparer.Ordinal))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (advertised.Count > 0)
                {
                    var check = MisconfigChecks.Methods;
                    issues.Add(new MisconfigIssue(check.Key, check, check.Severity, options.Url.ToString(),
                        $"Write methods advertised: {string.Join(", ", advertised)} (not tried)", [$"OPTIONS / → Allow: {allow}"], check.Impact, check.Recommendation));
                }
            }
        }
    }

    // ── HTTPS Enforcement ───────────────────────────────────────────────────────
    private static void CheckHttps(SiteScan scan, List<MisconfigIssue> issues, HashSet<string> checkedKeys)
    {
        var http = scan.HttpRoot;
        if (!Answered(http) || http.Status is not { } httpStatus)
        {
            return;
        }

        var httpUrl = $"http://{scan.Site}/";
        var httpsAnswers = scan.HttpsRoot.Status is not null;
        var httpsBroken = scan.HttpsRoot.Error == "tls_invalid"; // a certificate problem is SSL Certificates' finding
        var redirectsToHttps = httpStatus is >= 300 and < 400
            && http.Header("location") is { } location && location.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        // A login form over HTTP: on "/", on the page "/" redirects to over HTTP, or on "/login".
        checkedKeys.Add(MisconfigChecks.SensitiveOverHttp.Key);
        var login = scan.HttpPages.Where(Answered).Prepend(http)
            .FirstOrDefault(p => p.Status is >= 200 and < 300 && FirstMatch(PasswordFieldRegex(), p.Body) is not null);
        if (login is not null)
        {
            var check = MisconfigChecks.SensitiveOverHttp;
            var loginUrl = login.Url.ToString();
            issues.Add(new MisconfigIssue(check.Key, check, check.Severity, loginUrl, "A page with a password field is served over HTTP",
                [$"GET {loginUrl} → {login.Status!.Value.ToString(CultureInfo.InvariantCulture)} (no redirect to HTTPS)", "Page contains <input type=\"password\">"], check.Impact, check.Recommendation));
        }

        if (!httpsAnswers && !httpsBroken)
        {
            checkedKeys.Add(MisconfigChecks.NoHttps.Key);
            if (httpStatus is >= 200 and < 400 && !redirectsToHttps)
            {
                var check = MisconfigChecks.NoHttps;
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, httpUrl, "The site answers over HTTP only",
                    [$"GET https://{scan.Site}/ → no answer ({scan.HttpsRoot.Error ?? "unreachable"})", $"GET {httpUrl} → {httpStatus.ToString(CultureInfo.InvariantCulture)}"], check.Impact, check.Recommendation));
            }

            return;
        }

        if (httpsAnswers)
        {
            checkedKeys.Add(MisconfigChecks.NoRedirect.Key);
            if (httpStatus is >= 200 and < 300)
            {
                var check = MisconfigChecks.NoRedirect;
                issues.Add(new MisconfigIssue(check.Key, check, check.Severity, httpUrl, "HTTP requests are served without a redirect to HTTPS",
                    [$"GET {httpUrl} → {httpStatus.ToString(CultureInfo.InvariantCulture)} (expected 301 to https://{scan.Site}/)"], check.Impact, check.Recommendation));
            }
        }
    }

    // ── helpers ─────────────────────────────────────────────────────────────────
    private static string? FirstMatch(Regex regex, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        try
        {
            var match = regex.Match(text);
            return match.Success ? match.Value : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static IReadOnlyList<Match> AllMatches(Regex regex, string text)
    {
        try
        {
            return string.IsNullOrEmpty(text) ? [] : regex.Matches(text).Take(50).ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }
    }

    private static string Clip(string text) => OutboundSafety.CleanText(text.Trim(), 200) ?? string.Empty;

    /// <summary>The first 4 characters and a mask: enough to find the secret, useless to an attacker.</summary>
    internal static string Mask(string secret) =>
        secret.StartsWith("-----BEGIN", StringComparison.Ordinal) ? secret : $"{secret[..Math.Min(4, secret.Length)]}{new string('•', 8)}";

    private static string SecretKind(string secret) => secret switch
    {
        _ when secret.StartsWith("AKIA", StringComparison.Ordinal) => "An AWS access key",
        _ when secret.StartsWith("-----BEGIN", StringComparison.Ordinal) => "A private key",
        _ when secret.StartsWith("xox", StringComparison.Ordinal) => "A Slack token",
        _ when secret.StartsWith("ghp_", StringComparison.Ordinal) => "A GitHub token",
        _ => "A Stripe live secret key",
    };
}
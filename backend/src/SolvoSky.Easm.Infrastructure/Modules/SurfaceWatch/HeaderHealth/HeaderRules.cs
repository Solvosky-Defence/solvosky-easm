using System.Globalization;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;

/// <summary>One missing or weak security header of a site, or the single "all set" row of a site with nothing to fix.</summary>
internal sealed record HeaderIssue(
    string Key,
    string Name,
    string Check,
    FindingSeverity Severity,
    string Impact,
    string? Observed,
    string Recommendation);

/// <summary>The result for one site: its grade and the issues to write (one finding each).</summary>
internal sealed record HeaderReport(string Site, bool Evaluated, string? SkipReason, int Score, string Grade, IReadOnlyList<HeaderIssue> Issues)
{
    public bool AllSet => Evaluated && Issues.Count == 0;

    public string GradeBand => Grade switch
    {
        "A+" or "A" => "Grade A",
        "B" => "Grade B",
        _ => "Grade C/F",
    };
}

internal sealed record HeaderOutcome(string Key, string Title, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// Header Health rules: the security headers of a site's home page, judged by their VALUES, not only by presence
/// (a CSP with 'unsafe-inline' scripts or a 2-day HSTS protects little). Only a page the site really serves is judged:
/// a 2xx/3xx answer on the site's own host. Error pages and redirects to another host are not judged (the earlier
/// result stays). Not checked on purpose: Expect-CT (retired by browsers) and Cross-Origin-Embedder-Policy (only for
/// sites that need cross-origin isolation; setting it breaks most sites).
/// </summary>
internal static partial class HeaderRules
{
    public const string AllSetKey = "all_headers_set";
    public const string Missing = "Missing";
    public const string Weak = "Weak";
    public const string Pass = "Pass";

    /// <summary>Meta tags looked at for a CSP (the home page's head).</summary>
    private const int MaxMetaTags = 100;

    /// <summary>HSTS shorter than 180 days protects too little (and is below the preload minimum of one year).</summary>
    private const long MinHstsSeconds = 15_552_000;

    /// <summary>Every key a site can have a finding under (to load and resolve earlier findings).</summary>
    public static readonly IReadOnlyList<string> AllKeys =
    [
        "strict_transport_security", "content_security_policy", "x_frame_options", "x_content_type_options",
        "referrer_policy", "permissions_policy", "cross_origin_opener_policy", "cross_origin_resource_policy",
        "x_powered_by", "server", AllSetKey,
    ];

    /// <summary>A meta tag (CSP values never contain '&gt;').</summary>
    [GeneratedRegex(@"<meta\b[^>]{1,4500}>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MetaTagRegex();

    [GeneratedRegex("""(?<![\w-])http-equiv\s*=\s*["']?\s*content-security-policy\s*["'\s/>]""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex CspHttpEquivRegex();

    /// <summary>The content attribute, up to the SAME quote that opened it ('self' inside "…" must not end it).</summary>
    [GeneratedRegex("""(?<![\w-])content\s*=\s*(?:"([^"]{1,4000})"|'([^']{1,4000})')""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex ContentAttributeRegex();

    [GeneratedRegex(@"\d", RegexOptions.CultureInvariant)]
    private static partial Regex DigitRegex();

    public static HeaderReport Evaluate(string site, PageResult page)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(site);
        ArgumentNullException.ThrowIfNull(page);
        if (page.Status is not { } status || page.Url is null)
        {
            return Skipped(site, page.Error ?? "unreachable");
        }

        if (page.RedirectsTo is not null)
        {
            return Skipped(site, "redirects_to_other_host");
        }

        if (status is < 200 or >= 400)
        {
            return Skipped(site, SkipReason(status));
        }

        var headers = page.Headers;
        var https = page.Url.Scheme == Uri.UriSchemeHttps;
        var html = Header(headers, "content-type") is { } type && type.Contains("html", StringComparison.OrdinalIgnoreCase);
        var issues = new List<HeaderIssue>();

        CheckHsts(issues, headers, https);
        var headerCsp = Header(headers, "content-security-policy");
        var csp = headerCsp ?? (html ? MetaCsp(page.Html) : null);
        var directives = csp is null ? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) : ParseCsp(csp);
        if (html)
        {
            CheckCsp(issues, csp, directives, Header(headers, "content-security-policy-report-only") is not null);
            // frame-ancestors works only in a CSP sent as a header: browsers ignore it in a <meta> tag.
            CheckFraming(issues, headers, headerCsp is not null && directives.ContainsKey("frame-ancestors"));
            CheckPermissionsPolicy(issues, headers);
            CheckOpenerPolicy(issues, headers);
        }

        CheckNoSniff(issues, headers);
        CheckReferrerPolicy(issues, headers);
        CheckResourcePolicy(issues, headers);
        CheckDisclosure(issues, headers);

        var score = Math.Max(0, 100 - issues.Sum(i => Penalty(i.Severity)));
        var grade = issues.Count == 0 ? "A+" : score >= 90 ? "A" : score >= 75 ? "B" : score >= 55 ? "C" : "F";
        return new HeaderReport(site, true, null, score, grade, issues.OrderByDescending(i => i.Severity).ThenBy(i => i.Key, StringComparer.Ordinal).ToList());
    }

    /// <summary>The findings to write for an evaluated site: one per issue, or the single "all set" row.</summary>
    public static IReadOnlyList<HeaderOutcome> Outcomes(HeaderReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!report.Evaluated)
        {
            return [];
        }

        var vulnerable = report.Issues.Any(i => i.Severity >= FindingSeverity.High);
        var summary = report.AllSet
            ? "Grade A+ · all recommended headers set"
            : $"Grade {report.Grade} · {report.Issues.Count} header issue{(report.Issues.Count == 1 ? string.Empty : "s")}";
        IReadOnlyList<HeaderIssue> rows = report.AllSet
            ? [new HeaderIssue(AllSetKey, "All headers set", Pass, FindingSeverity.Low, "All recommended security headers are present on this site.", null, "No change indicated by this check.")]
            : report.Issues;

        var outcomes = new List<HeaderOutcome>(rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            var issue = rows[index];
            var tone = issue.Check == Pass ? Tone.Good : issue.Severity >= FindingSeverity.High ? Tone.Bad : Tone.Warn;
            var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                ["header"] = new(issue.Key, tone),
                ["impact"] = new(issue.Impact, Tone.Neutral),
            };

            var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["site"] = [report.Site],
                ["check"] = [issue.Check],
            };
            if (issue.Check != Pass)
            {
                facets["header"] = [issue.Key];
            }

            // Per-site groups on the site's first row only, so each site counts once.
            if (index == 0)
            {
                facets["gradeBand"] = [report.GradeBand];
                if (report.AllSet)
                {
                    facets["aplusSite"] = [report.Site];
                }

                if (vulnerable)
                {
                    facets["vulnerableSite"] = [report.Site];
                }
            }

            var lines = new List<string> { issue.Observed is null ? $"{issue.Name}: not set" : $"{issue.Name}: {issue.Observed}", $"Site grade {report.Grade} (score {report.Score.ToString(CultureInfo.InvariantCulture)}/100)" };
            var card = new EvidenceCard(issue.Name, issue.Check, tone, lines, issue.Observed is null ? [] : [issue.Observed], issue.Recommendation);
            var note = issue.Check == Pass ? null : $"{issue.Name} {issue.Check.ToLowerInvariant()}";
            var title = issue.Check == Pass ? $"All security headers set on {report.Site}" : $"{issue.Name} {issue.Check.ToLowerInvariant()} on {report.Site}";
            outcomes.Add(new HeaderOutcome(issue.Key, title, new RuleResult(issue.Severity, note), new FindingEvidence(summary, report.Grade, columns, [card], facets)));
        }

        return outcomes;
    }

    private static HeaderReport Skipped(string site, string reason) => new(site, false, reason, 0, "-", []);

    /// <summary>
    /// Why a page with this status is not judged: the headers of a block page (bot protection, login wall), a rate
    /// limit or an error page are those of the gateway, not of the site, so judging them would give false results.
    /// </summary>
    internal static string SkipReason(int status) => status switch
    {
        401 or 403 => "blocked",
        429 => "rate_limited",
        >= 500 => "server_error",
        _ => "error_page",
    };

    /// <summary>
    /// The first value when a header was sent more than once (the probe joins repeats with ", "): browsers use the
    /// first Strict-Transport-Security and X-Content-Type-Options value. Neither value ever contains a comma.
    /// </summary>
    private static string? FirstValue(string? value) =>
        value?.Split(',', 2)[0].Trim() is { Length: > 0 } first ? first : null;

    private static int Penalty(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Critical => 30,
        FindingSeverity.High => 20,
        FindingSeverity.Medium => 10,
        _ => 3,
    };

    private static string? Header(IReadOnlyDictionary<string, string> headers, string name) =>
        headers.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    private static void CheckHsts(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers, bool https)
    {
        const string Key = "strict_transport_security";
        const string Name = "Strict-Transport-Security";
        const string Recommended = "Serve the site only over HTTPS and send Strict-Transport-Security: max-age=31536000; includeSubDomains.";
        if (!https)
        {
            issues.Add(new HeaderIssue(Key, Name, Missing, FindingSeverity.High,
                "The site is served over plain HTTP, so HSTS cannot apply and traffic can be read or changed in transit.", null,
                "Serve the site over HTTPS, redirect HTTP to HTTPS, then send Strict-Transport-Security: max-age=31536000; includeSubDomains."));
            return;
        }

        var value = FirstValue(Header(headers, "strict-transport-security"));
        if (value is null)
        {
            issues.Add(new HeaderIssue(Key, Name, Missing, FindingSeverity.High,
                "Without HSTS, users can be downgraded to plain HTTP by an on-path attacker (SSL stripping).", null, Recommended));
            return;
        }

        var maxAge = HstsMaxAge(value);
        if (maxAge is null)
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, "The HSTS header has no valid max-age, so browsers ignore it.", value, Recommended));
        }
        else if (maxAge == 0)
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.High, "max-age=0 switches HSTS off for this site.", value, Recommended));
        }
        else if (maxAge < MinHstsSeconds)
        {
            var days = (maxAge.Value / 86_400).ToString(CultureInfo.InvariantCulture);
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium,
                $"HSTS lasts only {days} days; after that, browsers accept plain HTTP again.", value, Recommended));
        }
    }

    /// <summary>max-age in seconds from an HSTS value, or null when missing or not a number.</summary>
    internal static long? HstsMaxAge(string value)
    {
        foreach (var part in value.Split(';'))
        {
            var pair = part.Trim();
            if (!pair.StartsWith("max-age", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            var number = equals < 0 ? string.Empty : pair[(equals + 1)..].Trim().Trim('"');
            return long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ? seconds : null;
        }

        return null;
    }

    private static string? MetaCsp(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return null;
        }

        try
        {
            foreach (Match tag in MetaTagRegex().Matches(html).Take(MaxMetaTags))
            {
                if (!CspHttpEquivRegex().IsMatch(tag.Value))
                {
                    continue;
                }

                var content = ContentAttributeRegex().Match(tag.Value);
                if (content.Success)
                {
                    var value = content.Groups[1].Success ? content.Groups[1].Value : content.Groups[2].Value;
                    return OutboundSafety.CleanText(System.Net.WebUtility.HtmlDecode(value), 4096);
                }
            }

            return null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    /// <summary>CSP directives (lower-case names) and their sources; several policies are merged (the first directive of a name wins).</summary>
    internal static Dictionary<string, IReadOnlyList<string>> ParseCsp(string policy)
    {
        var directives = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var part in policy.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tokens = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                continue;
            }

            directives.TryAdd(tokens[0].ToLowerInvariant(), tokens.Skip(1).Select(t => t.ToLowerInvariant()).ToList());
        }

        return directives;
    }

    private static void CheckCsp(List<HeaderIssue> issues, string? csp, IReadOnlyDictionary<string, IReadOnlyList<string>> directives, bool reportOnly)
    {
        const string Key = "content_security_policy";
        const string Name = "Content-Security-Policy";
        const string Recommended = "Publish a Content-Security-Policy that limits scripts to your own origins (e.g. default-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'), using nonces or hashes instead of 'unsafe-inline'.";
        if (csp is null)
        {
            issues.Add(reportOnly
                ? new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, "The policy is only in report-only mode, so injected scripts still run.", null, Recommended)
                : new HeaderIssue(Key, Name, Missing, FindingSeverity.High, "No CSP is published, so injected scripts run without restriction (XSS).", null, Recommended));
            return;
        }

        var scripts = directives.GetValueOrDefault("script-src") ?? directives.GetValueOrDefault("default-src");
        if (scripts is null)
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, "The policy sets no script-src or default-src, so scripts are not restricted.", csp, Recommended));
            return;
        }

        var problems = new List<string>();
        var hasNonceOrHash = scripts.Any(s => s.StartsWith("'nonce-", StringComparison.Ordinal) || s.StartsWith("'sha256-", StringComparison.Ordinal) || s.StartsWith("'sha384-", StringComparison.Ordinal) || s.StartsWith("'sha512-", StringComparison.Ordinal));

        // With 'strict-dynamic', browsers ignore host and scheme sources and 'unsafe-inline' (the recommended "strict CSP"
        // lists https: and 'unsafe-inline' only as a fallback for old browsers), so they do not open the policy.
        var strictDynamic = scripts.Contains("'strict-dynamic'");
        if (scripts.Contains("'unsafe-inline'") && !hasNonceOrHash && !strictDynamic)
        {
            problems.Add("allows inline scripts ('unsafe-inline')");
        }

        if (scripts.Contains("'unsafe-eval'"))
        {
            problems.Add("allows eval ('unsafe-eval')");
        }

        if (!strictDynamic && scripts.Any(s => s is "*" or "http:" or "https:" or "data:"))
        {
            problems.Add("allows scripts from any site");
        }

        if (problems.Count > 0)
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, $"The policy {string.Join(", ", problems)}, so it does little against XSS.", csp, Recommended));
        }
    }

    private static void CheckFraming(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers, bool frameAncestorsHeader)
    {
        const string Key = "x_frame_options";
        const string Name = "X-Frame-Options";
        const string Recommended = "Send X-Frame-Options: DENY (or SAMEORIGIN), or the CSP directive frame-ancestors 'none' / 'self' in the Content-Security-Policy header.";
        if (frameAncestorsHeader)
        {
            return; // CSP frame-ancestors (header) replaces X-Frame-Options
        }

        var value = Header(headers, "x-frame-options");
        if (value is null)
        {
            issues.Add(new HeaderIssue(Key, Name, Missing, FindingSeverity.Medium, "The page can be framed by other sites, enabling clickjacking.", null, Recommended));
            return;
        }

        // Sent more than once: the same value counts once; different values are invalid and browsers ignore them.
        var values = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => v.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (values is not ["DENY"] and not ["SAMEORIGIN"])
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, "The value is not DENY or SAMEORIGIN (ALLOW-FROM and conflicting values are ignored by browsers), so framing is not blocked.", value, Recommended));
        }
    }

    private static void CheckNoSniff(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        var value = Header(headers, "x-content-type-options");
        if (value is null || !string.Equals(FirstValue(value), "nosniff", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new HeaderIssue("x_content_type_options", "X-Content-Type-Options", value is null ? Missing : Weak, FindingSeverity.Low,
                "Browsers may guess content types (MIME sniffing) and run uploaded files as scripts.", value, "Send X-Content-Type-Options: nosniff."));
        }
    }

    private static void CheckReferrerPolicy(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        const string Key = "referrer_policy";
        const string Name = "Referrer-Policy";
        const string Recommended = "Send Referrer-Policy: strict-origin-when-cross-origin (or no-referrer).";
        var value = Header(headers, "referrer-policy");
        if (value is null)
        {
            issues.Add(new HeaderIssue(Key, Name, Missing, FindingSeverity.Low, "No explicit policy: older browsers send full page addresses (with any tokens in them) to other sites.", null, Recommended));
            return;
        }

        // The last policy the browser understands wins.
        var effective = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault()?.ToLowerInvariant();
        if (effective == "unsafe-url")
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Medium, "unsafe-url sends the full page address, even from HTTPS to HTTP sites.", value, Recommended));
        }
        else if (effective == "no-referrer-when-downgrade")
        {
            issues.Add(new HeaderIssue(Key, Name, Weak, FindingSeverity.Low, "Full page addresses are sent to every other HTTPS site.", value, Recommended));
        }
    }

    private static void CheckPermissionsPolicy(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        if (Header(headers, "permissions-policy") is null && Header(headers, "feature-policy") is null)
        {
            issues.Add(new HeaderIssue("permissions_policy", "Permissions-Policy", Missing, FindingSeverity.Low,
                "Embedded content may use sensitive browser features (camera, microphone, location) without restriction.", null,
                "Send a Permissions-Policy that turns off unused features, e.g. camera=(), microphone=(), geolocation=()."));
        }
    }

    private static void CheckOpenerPolicy(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        var value = Header(headers, "cross-origin-opener-policy");
        if (value is null || value.Equals("unsafe-none", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new HeaderIssue("cross_origin_opener_policy", "Cross-Origin-Opener-Policy", value is null ? Missing : Weak, FindingSeverity.Low,
                "Pages opened from other sites share the browsing context, risking tab-nabbing and cross-window leaks.", value,
                "Send Cross-Origin-Opener-Policy: same-origin (or same-origin-allow-popups if the site opens payment or login pop-ups)."));
        }
    }

    private static void CheckResourcePolicy(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        if (Header(headers, "cross-origin-resource-policy") is null)
        {
            issues.Add(new HeaderIssue("cross_origin_resource_policy", "Cross-Origin-Resource-Policy", Missing, FindingSeverity.Low,
                "Other sites can load this response cross-origin, which helps side-channel attacks.", null,
                "Send Cross-Origin-Resource-Policy: same-origin (or same-site)."));
        }
    }

    private static void CheckDisclosure(List<HeaderIssue> issues, IReadOnlyDictionary<string, string> headers)
    {
        if (Header(headers, "x-powered-by") is { } poweredBy)
        {
            issues.Add(new HeaderIssue("x_powered_by", "X-Powered-By", Weak, FindingSeverity.Low,
                "The header names the platform behind the site, helping attackers pick known exploits.", poweredBy, "Remove the X-Powered-By header."));
        }

        if (Header(headers, "server") is { } server && DigitRegex().IsMatch(server))
        {
            issues.Add(new HeaderIssue("server", "Server", Weak, FindingSeverity.Low,
                "The Server header shows the exact software version, helping attackers pick known exploits.", server, "Hide the version number in the Server header (e.g. server_tokens off for nginx, ServerTokens Prod for Apache)."));
        }
    }
}
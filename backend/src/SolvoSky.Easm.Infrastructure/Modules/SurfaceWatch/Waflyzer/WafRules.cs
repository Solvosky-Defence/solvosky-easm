using System.Globalization;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.Waflyzer;

internal sealed record WafOutcome(string Waf, string Blocking, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// WAFlyzer rules for one web site. A firewall is detected from vendor markers in the normal response (headers,
/// cookie names), the CNAME chain and the address (Cloudflare's network), or because the harmless test request with
/// attack-like text was blocked (403/406/501, a vendor block page or a dropped connection, while the normal request was
/// answered). A CDN alone (CloudFront, Fastly, Akamai …) is not counted as a firewall.
/// <list type="bullet">
/// <item>Firewall detected and the test request blocked: Low.</item>
/// <item>Firewall detected, test not possible (probe off, or the normal request was blocked too): Low.</item>
/// <item>Firewall detected but the test request was NOT blocked (monitor mode or rules off): Medium.</item>
/// <item>No firewall detected, test not possible: Medium.</item>
/// <item>No firewall detected and the test request reached the site: High.</item>
/// </list>
/// </summary>
internal static class WafRules
{
    public const string Detected = "Detected";
    public const string NotDetected = "Not detected";

    public const string Blocking = "Blocking";
    public const string NotBlocking = "Not blocking";
    public const string NotTested = "Not tested";

    public const string UnknownVendor = "Unknown WAF";

    /// <summary>
    /// The test request: the site's home page with attack-like text (script tag, SQL condition, path traversal) in one
    /// query parameter that no application uses. It is a plain GET – nothing is changed on the site.
    /// </summary>
    public const string ProbePath = "/?solvosky_waf_check=%3Cscript%3Ealert(1)%3C%2Fscript%3E%27%20OR%20%271%27%3D%271%20..%2F..%2F..%2Fetc%2Fpasswd";

    private static readonly HashSet<int> BlockStatuses = [403, 406, 418, 419, 501, 999];

    /// <summary>
    /// Whether the normal response is the site's own answer that a test can be compared with: answered, not a block
    /// page or rate limit, not a server error.
    /// </summary>
    public static bool IsComparable(PageResult baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        return baseline.Status is { } status && status < 500 && status is not (401 or 403 or 429) && !BlockStatuses.Contains(status);
    }

    /// <summary>True when the test request was blocked; null when the normal response cannot be compared.</summary>
    public static bool? WasBlocked(PageResult baseline, PageResult probe)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(probe);
        if (!IsComparable(baseline))
        {
            return null;
        }

        if (probe.Status is null)
        {
            // The connection was dropped only for the attack-like request: a firewall reset it.
            return probe.Error == "unreachable" ? true : (bool?)null;
        }

        if (probe.Status is { } status && BlockStatuses.Contains(status))
        {
            return true;
        }

        return WafSignatures.BlockPageVendor(probe.Html) is not null && WafSignatures.BlockPageVendor(baseline.Html) is null;
    }

    /// <summary>
    /// The outcome, or null when the site could not be judged (no answer, or a server error with no firewall marker):
    /// the last result is then kept.
    /// </summary>
    public static WafOutcome? Evaluate(string host, IReadOnlyList<EdgeSighting> passive, PageResult baseline, PageResult? probe)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(passive);
        ArgumentNullException.ThrowIfNull(baseline);

        var sightings = passive.ToList();
        if (baseline.Status is not null && WafSignatures.BlockPageVendor(baseline.Html) is { } challenge && baseline.Status is 401 or 403 or 429 or 503)
        {
            sightings.Add(new EdgeSighting(challenge, EdgeKind.Waf, $"block page on the normal request (HTTP {Code(baseline.Status)})"));
        }

        var blocked = probe is null ? null : WasBlocked(baseline, probe);
        if (blocked == true && probe!.Status is not null && WafSignatures.BlockPageVendor(probe.Html) is { } blocker)
        {
            sightings.Add(new EdgeSighting(blocker, EdgeKind.Waf, "block page on the test request"));
        }

        var wafVendors = sightings.Where(s => s.Kind == EdgeKind.Waf).Select(s => s.Vendor).Distinct(StringComparer.Ordinal).ToList();
        var cdnVendors = sightings.Where(s => s.Kind == EdgeKind.Cdn).Select(s => s.Vendor).Distinct(StringComparer.Ordinal).ToList();
        if (baseline.Status is null || (!IsComparable(baseline) && wafVendors.Count == 0))
        {
            return null;
        }

        var detected = wafVendors.Count > 0 || blocked == true;
        var vendor = wafVendors.Count > 0 ? Names(wafVendors) : blocked == true ? UnknownVendor : cdnVendors.Count > 0 ? Names(cdnVendors) : "—";
        var blocking = blocked switch { true => Blocking, false => NotBlocking, null => NotTested };

        FindingSeverity severity;
        string issue;
        if (detected && blocked == true)
        {
            severity = FindingSeverity.Low;
            issue = $"{vendor} blocked a harmless attack-like test request";
        }
        else if (detected && blocked == false)
        {
            severity = FindingSeverity.Medium;
            issue = $"{vendor} is in front of the site, but a harmless attack-like test request was not blocked: check that the firewall rules are on and in blocking mode";
        }
        else if (detected)
        {
            severity = FindingSeverity.Low;
            issue = $"{vendor} detected in front of the site";
        }
        else if (blocked == false)
        {
            severity = FindingSeverity.High;
            issue = cdnVendors.Count > 0
                ? $"Served through {vendor}, but no web application firewall was seen and an attack-like test request reached the site"
                : "No web application firewall detected: an attack-like test request reached the site";
        }
        else
        {
            severity = FindingSeverity.Medium;
            issue = cdnVendors.Count > 0 ? $"Served through {vendor}; no web application firewall detected" : "No web application firewall detected";
        }

        var waf = detected ? Detected : NotDetected;
        var tone = !detected ? Tone.Bad : blocked == false ? Tone.Warn : Tone.Good;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["asset"] = new(host, Tone.Neutral),
            ["waf"] = new(waf, detected ? Tone.Good : Tone.Bad),
            ["vendor"] = new(vendor, Tone.Neutral),
            ["issue"] = new(issue, tone),
        };
        List<string> vendorFacet = !detected ? ["None"] : wafVendors.Count > 0 ? wafVendors : [UnknownVendor];
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["asset"] = [host],
            ["waf"] = [waf],
            ["vendor"] = vendorFacet,
            ["blocking"] = [blocking],
        };

        var lines = new List<string>();
        lines.AddRange(sightings.Select(s => $"{s.Vendor} ({(s.Kind == EdgeKind.Waf ? "firewall" : "CDN")}): {s.Evidence}").Distinct(StringComparer.Ordinal));
        lines.Add($"Normal request: HTTP {Code(baseline.Status)}");
        lines.Add(probe is null
            ? "Test request: not sent (WAF probe switched off)"
            : $"Test request: {(probe.Status is null ? "connection dropped" : $"HTTP {Code(probe.Status)}")} – {blocking.ToLowerInvariant()}");
        lines.Add(issue);
        var recommendation = !detected
            ? "Put the site behind a web application firewall (cloud WAF or the CDN's WAF) with managed rules in blocking mode."
            : blocked == false
                ? "Switch the firewall rules from monitor (log only) to blocking mode, with the managed rule sets for XSS and SQL injection on."
                : "No change indicated by this check. Keep the managed rule sets up to date.";
        var card = new EvidenceCard("Web application firewall", waf, tone, lines, [], recommendation);
        return new WafOutcome(waf, blocking, new RuleResult(severity, issue), new FindingEvidence(issue, null, columns, [card], facets));
    }

    private static string Names(IReadOnlyList<string> vendors) => vendors.Count <= 2 ? string.Join(", ", vendors) : $"{vendors[0]}, {vendors[1]} +{(vendors.Count - 2).ToString(CultureInfo.InvariantCulture)}";

    private static string Code(int? status) => status?.ToString(CultureInfo.InvariantCulture) ?? "—";
}
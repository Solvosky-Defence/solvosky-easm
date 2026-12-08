using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.SubdomainTakeover;

internal sealed record TakeoverOutcome(string State, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// What the scanner saw for one host with a CNAME that leaves the organisation's domain.
/// <paramref name="Dangling"/>: both resolvers agree the CNAME target does not exist (NXDOMAIN).
/// <paramref name="UnregisteredDomain"/>: for a dangling target, the target's own domain that does not exist either
/// (free to register, or expired). <paramref name="UnclaimedPage"/>: the provider answered with its "no such
/// resource" page.
/// </summary>
internal sealed record TakeoverObservation(
    string Host,
    IReadOnlyList<string> CnameChain,
    bool Dangling,
    string? UnregisteredDomain,
    bool UnclaimedPage);

/// <summary>
/// Subdomain Takeover rules (one finding per host whose CNAME points outside the organisation's domain):
/// <list type="bullet">
/// <item>Vulnerable, Critical: the CNAME target does not exist at a provider where anyone can create it (Azure, Elastic
/// Beanstalk); the target's domain is not registered; or the provider shows its "no such resource" page
/// (GitHub Pages, S3, Pantheon …). Providers where this works only in some set-ups (Heroku, Shopify, Fastly …): High.</item>
/// <item>Dangling, High: the CNAME target does not exist, provider unknown – nothing serves the name now, and whoever
/// gets the target can serve content on it.</item>
/// <item>Safe, Low: the target exists and the resource is claimed. Counted so every external CNAME is monitored.</item>
/// </list>
/// </summary>
internal static class TakeoverRules
{
    public const string Vulnerable = "Vulnerable";
    public const string DanglingState = "Dangling";
    public const string Safe = "Safe";

    /// <summary>The part of the chain outside the organisation's domain; empty when the CNAME stays inside it.</summary>
    public static IReadOnlyList<string> ExternalTargets(IReadOnlyList<string> cnameChain, string rootDomain)
    {
        ArgumentNullException.ThrowIfNull(cnameChain);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDomain);
        var root = TakeoverProviders.Normalize(rootDomain);
        return cnameChain
            .Select(TakeoverProviders.Normalize)
            .Where(name => name.Length > 0 && name != root && !name.EndsWith("." + root, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Names to check, from the closest parent down, to see whether the target's own domain exists:
    /// a.b.example.com → example.com, b.example.com (the target itself is not included).
    /// </summary>
    public static IReadOnlyList<string> ParentDomains(string target)
    {
        var labels = TakeoverProviders.Normalize(target).Split('.', StringSplitOptions.RemoveEmptyEntries);
        var parents = new List<string>();
        for (var count = 2; count < labels.Length; count++)
        {
            parents.Add(string.Join('.', labels[^count..]));
        }

        return parents;
    }

    public static TakeoverOutcome Evaluate(TakeoverObservation seen, string rootDomain)
    {
        ArgumentNullException.ThrowIfNull(seen);
        var external = ExternalTargets(seen.CnameChain, rootDomain);
        if (external.Count == 0)
        {
            throw new ArgumentException("The CNAME does not leave the organisation's domain.", nameof(seen));
        }

        var match = TakeoverProviders.Find(external);
        var target = match?.Target ?? external[^1];
        var provider = match?.Provider.Name ?? ServiceName(target);

        string state;
        FindingSeverity severity;
        string reason;
        if (seen.Dangling && match is { Provider.NxDomain: true })
        {
            state = Vulnerable;
            severity = FindingSeverity.Critical;
            reason = $"CNAME points to {target} at {provider}, which does not exist: anyone can create it there and serve content on {seen.Host}";
        }
        else if (seen.Dangling && seen.UnregisteredDomain is { } free)
        {
            state = Vulnerable;
            severity = FindingSeverity.Critical;
            reason = $"CNAME points to {target}, and its domain {free} does not exist (not registered or expired): whoever registers it controls {seen.Host}";
        }
        else if (seen.Dangling)
        {
            state = DanglingState;
            severity = FindingSeverity.High;
            reason = $"CNAME points to {target}, which does not exist: whoever can create that name controls {seen.Host}";
        }
        else if (seen.UnclaimedPage && match is { } claimable)
        {
            state = Vulnerable;
            severity = claimable.Provider.Confidence == TakeoverConfidence.Vulnerable ? FindingSeverity.Critical : FindingSeverity.High;
            reason = $"{provider} answers that no resource is set up for {seen.Host}: anyone with a {provider} account may claim it";
        }
        else
        {
            state = Safe;
            severity = FindingSeverity.Low;
            reason = $"CNAME to {provider} ({target}); the resource exists and is in use";
        }

        var tone = state == Safe ? Tone.Good : state == DanglingState ? Tone.Warn : Tone.Bad;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["subdomain"] = new(seen.Host, Tone.Neutral),
            ["cname"] = new(target, Tone.Neutral),
            ["provider"] = new(provider, Tone.Neutral),
            ["state"] = new(state, tone),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["state"] = [state],
            ["provider"] = [provider],
        };

        var lines = new List<string>
        {
            $"CNAME chain: {seen.Host} → {string.Join(" → ", seen.CnameChain.Select(TakeoverProviders.Normalize))}",
            seen.Dangling ? $"DNS: {target} does not exist (both resolvers)" : "DNS: the target resolves",
        };
        if (match is { } known)
        {
            lines.Add($"Provider: {known.Provider.Name}{(known.Provider.Confidence == TakeoverConfidence.EdgeCase ? " (claimable in some set-ups only)" : string.Empty)}");
        }

        if (seen.UnclaimedPage)
        {
            lines.Add($"The provider's \"no such resource\" page is served for {seen.Host}");
        }

        lines.Add(reason);
        var recommendation = state == Safe
            ? "No change indicated. Remove the CNAME record as soon as the service is no longer used."
            : $"Remove the CNAME record of {seen.Host} now, or create the resource at {provider} under your own account before someone else does.";
        var card = new EvidenceCard("Subdomain takeover", state, tone, lines, [.. seen.CnameChain.Select(TakeoverProviders.Normalize)], recommendation);
        return new TakeoverOutcome(state, new RuleResult(severity, reason), new FindingEvidence(reason, null, columns, [card], facets));
    }

    /// <summary>
    /// Name of the service behind a target for the Provider column: a few well-known platforms, else the target's
    /// last two labels (three for a country domain like example.co.uk).
    /// </summary>
    public static string ServiceName(string target)
    {
        var name = TakeoverProviders.Normalize(target);
        foreach (var (suffix, service) in KnownServices)
        {
            if (name == suffix || name.EndsWith("." + suffix, StringComparison.Ordinal))
            {
                return service;
            }
        }

        var labels = name.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var take = labels.Length >= 3 && labels[^1].Length == 2 && SecondLevel.Contains(labels[^2]) ? 3 : 2;
        return string.Join('.', labels[^Math.Min(take, labels.Length)..]);
    }

    private static readonly HashSet<string> SecondLevel = new(StringComparer.Ordinal) { "co", "com", "net", "org", "gov", "ac", "edu", "gen", "firm", "ind", "ltd", "plc" };

    private static readonly (string Suffix, string Service)[] KnownServices =
    [
        ("cloudfront.net", "Amazon CloudFront"),
        ("amazonaws.com", "Amazon Web Services"),
        ("awsglobalaccelerator.com", "Amazon Web Services"),
        ("akamaiedge.net", "Akamai"),
        ("edgekey.net", "Akamai"),
        ("edgesuite.net", "Akamai"),
        ("akamai.net", "Akamai"),
        ("cdn.cloudflare.net", "Cloudflare"),
        ("azurefd.net", "Azure Front Door"),
        ("t-msedge.net", "Azure Front Door"),
        ("netlify.app", "Netlify"),
        ("netlify.com", "Netlify"),
        ("vercel-dns.com", "Vercel"),
        ("vercel.app", "Vercel"),
        ("googlehosted.com", "Google"),
        ("ghs.google.com", "Google"),
        ("wpengine.com", "WP Engine"),
        ("incapdns.net", "Imperva"),
        ("sendgrid.net", "SendGrid"),
        ("hubspot.net", "HubSpot"),
        ("zendesk.com", "Zendesk"),
        ("freshdesk.com", "Freshdesk"),
        ("webflow.io", "Webflow"),
        ("wixdns.net", "Wix"),
        ("squarespace.com", "Squarespace"),
        ("outlook.com", "Microsoft 365"),
        ("office.com", "Microsoft 365"),
    ];
}
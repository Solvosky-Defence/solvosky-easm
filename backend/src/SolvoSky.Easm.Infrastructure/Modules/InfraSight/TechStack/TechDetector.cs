using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <param name="FoundIn">Where it was seen, e.g. "X-Powered-By header", "page HTML", "implied by WordPress".</param>
/// <param name="Snippet">The exact evidence (header line, cookie name, HTML fragment), cleaned and clipped.</param>
internal sealed record DetectedTech(string Name, string Category, string? Version, string FoundIn, string? Snippet, string? EolProduct);

/// <summary>
/// Matches a fetched page (and the host's CNAME chain) against <see cref="TechSignatures"/>, then adds what the page's
/// links and generator tag reveal (<see cref="TechLinks"/>) and the technologies implied by those found.
/// </summary>
internal static class TechDetector
{
    private const int MaxSnippet = 160;

    /// <summary>Most technologies listed per host (the table and evidence stay readable).</summary>
    public const int MaxTechnologies = 60;

    /// <param name="organisationDomain">The scanned domain: links inside it count as the site's own (page types).</param>
    public static IReadOnlyList<DetectedTech> Detect(PageResult page, IReadOnlyList<string> cnameChain, string? organisationDomain = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(cnameChain);
        var found = new Dictionary<string, DetectedTech>(StringComparer.Ordinal);

        foreach (var signature in TechSignatures.All)
        {
            foreach (var rule in signature.Rules)
            {
                if (Match(rule, page, cnameChain) is not { } hit)
                {
                    continue;
                }

                var detected = new DetectedTech(signature.Name, signature.Category, hit.Version, hit.FoundIn, hit.Snippet, signature.EolProduct);
                // Keep the best evidence: one that reveals a version wins over one that does not.
                if (!found.TryGetValue(signature.Name, out var existing) || (existing.Version is null && detected.Version is not null))
                {
                    found[signature.Name] = detected;
                }

                if (detected.Version is not null)
                {
                    break;
                }
            }
        }

        // What the links (own page types, public CDN packages, third-party services) and the generator tag show.
        foreach (var detected in TechLinks.Detect(page, organisationDomain))
        {
            if (!found.TryGetValue(detected.Name, out var existing) || (existing.Version is null && detected.Version is not null))
            {
                found[detected.Name] = detected;
            }
        }

        // Technologies implied by what was found (WordPress runs on PHP), without a version.
        foreach (var tech in found.Values.ToList())
        {
            foreach (var implied in TechSignatures.Find(tech.Name)?.Implies ?? Array.Empty<string>())
            {
                if (!found.ContainsKey(implied) && TechSignatures.Find(implied) is { } signature)
                {
                    found[implied] = new DetectedTech(implied, signature.Category, null, $"implied by {tech.Name}", null, signature.EolProduct);
                }
            }
        }

        return found.Values
            .OrderBy(t => Array.IndexOf(TechSignatures.CategoryPriority, t.Category) is var i && i >= 0 ? i : int.MaxValue)
            .ThenBy(t => t.Name, StringComparer.Ordinal)
            .Take(MaxTechnologies)
            .ToList();
    }

    private sealed record Hit(string? Version, string FoundIn, string? Snippet);

    private static Hit? Match(SignalRule rule, PageResult page, IReadOnlyList<string> cnameChain)
    {
        switch (rule.Source)
        {
            case SignalSource.Header when rule.Header is not null && page.Headers.TryGetValue(rule.Header, out var value):
                return Test(rule.Pattern, value) is { } header
                    ? new Hit(Version(header), $"{HeaderLabel(rule.Header)} header", Clip($"{HeaderLabel(rule.Header)}: {value}"))
                    : null;

            case SignalSource.Cookie:
                var cookie = page.CookieNames.FirstOrDefault(c => rule.Pattern.IsMatch(c));
                return cookie is null ? null : new Hit(null, "cookie name", $"Set-Cookie: {cookie}=…");

            case SignalSource.Html when page.Html.Length > 0:
                return Test(rule.Pattern, page.Html) is { } html ? new Hit(Version(html), "page HTML", Clip(html.Value)) : null;

            case SignalSource.Cname:
                var target = cnameChain.FirstOrDefault(c => rule.Pattern.IsMatch(c.TrimEnd('.')));
                return target is null ? null : new Hit(null, "DNS CNAME", $"CNAME → {target}");

            default:
                return null;
        }
    }

    private static Match? Test(Regex pattern, string input)
    {
        try
        {
            var match = pattern.Match(input);
            return match.Success ? match : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static string? Version(Match match)
    {
        var group = match.Groups["v"];
        return group.Success && group.Value.Length is > 0 and <= 20 ? group.Value : null;
    }

    private static string HeaderLabel(string name) =>
        string.Join('-', name.Split('-').Select(p => p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..]));

    private static string? Clip(string text) => OutboundSafety.CleanText(text, MaxSnippet);
}
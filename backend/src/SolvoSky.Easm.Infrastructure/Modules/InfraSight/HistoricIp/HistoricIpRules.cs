using System.Globalization;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

/// <summary>An address a host has used, when it was seen and by which sources.</summary>
internal sealed record IpHistory(string Ip, DateTimeOffset? FirstSeen, DateTimeOffset? LastSeen, IReadOnlyList<string> Sources);

/// <summary>Location and network of an address ("Mumbai, India" · "Cloudflare, Inc." · AS13335).</summary>
internal sealed record IpPlace(string? Location, string? CountryCode, string? Network, string? Asn)
{
    public static IpPlace From(string? city, string? country, string? countryCode, string? network, string? asn)
    {
        var location = string.Join(", ", new[] { city, country }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return new IpPlace(location.Length == 0 ? null : location, countryCode, network, asn);
    }
}

internal sealed record HostFacts(
    string Host,
    IReadOnlySet<string> Current,
    IReadOnlyList<string> CnameChain,
    IReadOnlyList<IpHistory> Addresses,
    IReadOnlyDictionary<string, IpPlace> Places);

internal sealed record IpOutcome(string Ip, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// Severity per address: an earlier address that still serves the site behind today's CDN/WAF (origin exposed)
/// High; a current address on a new country or network since an address used in the last 30 days (hosting moved)
/// Medium; everything else Low (history record).
/// </summary>
internal static partial class HistoricIpRules
{
    private static readonly TimeSpan RecentChange = TimeSpan.FromDays(30);

    /// <summary>Networks of CDN / WAF edges (by the owner name the location services report).</summary>
    [GeneratedRegex("cloudflare|akamai|fastly|incapsula|imperva|sucuri|stackpath|cdn77|edgecast|limelight|cachefly|bunny", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EdgeNetworkRegex();

    /// <summary>CNAME targets of CDN / WAF services (CloudFront and Azure share their network with other services).</summary>
    [GeneratedRegex(@"\.(cloudfront\.net|cdn\.cloudflare\.net|akamaiedge\.net|edgekey\.net|edgesuite\.net|fastly\.net|fastlylb\.net|incapdns\.net|azurefd\.net|azureedge\.net|sucuri\.net)\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EdgeCnameRegex();

    public static bool IsEdgeNetwork(string network) => EdgeNetworkRegex().IsMatch(network);

    /// <summary>The CDN / WAF the host is behind today (by CNAME or by the network of its current addresses), else null.</summary>
    public static string? EdgeProvider(HostFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var cname = facts.CnameChain.FirstOrDefault(c => EdgeCnameRegex().IsMatch(c));
        if (cname is not null)
        {
            return EdgeCnameRegex().Match(cname).Groups[1].Value switch
            {
                "cloudfront.net" => "Amazon CloudFront",
                "azurefd.net" or "azureedge.net" => "Azure Front Door",
                "incapdns.net" => "Imperva",
                "fastly.net" or "fastlylb.net" => "Fastly",
                "sucuri.net" => "Sucuri",
                "cdn.cloudflare.net" => "Cloudflare",
                _ => "Akamai",
            };
        }

        var networks = facts.Current
            .Select(ip => facts.Places.TryGetValue(ip, out var place) ? place.Network : null)
            .ToList();
        if (networks.Count == 0 || !networks.All(n => n is not null && IsEdgeNetwork(n)))
        {
            return null;
        }

        var name = EdgeNetworkRegex().Match(networks[0]!).Value;
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }

    public static IReadOnlyList<IpOutcome> Evaluate(HostFacts facts, IReadOnlyDictionary<string, string> exposed, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(exposed);
        var edge = EdgeProvider(facts);
        var moved = HostingMove(facts, now);
        var outcomes = new List<IpOutcome>(facts.Addresses.Count);

        foreach (var address in facts.Addresses)
        {
            var isCurrent = facts.Current.Contains(address.Ip);
            facts.Places.TryGetValue(address.Ip, out var place);
            var exposure = exposed.GetValueOrDefault(address.Ip);

            string state;
            string stateTone;
            RuleResult rule;
            string summary;
            if (exposure is not null)
            {
                (state, stateTone) = ("Origin exposed", Tone.Bad);
                rule = new RuleResult(FindingSeverity.High, $"Origin still reachable behind {edge}");
                summary = $"Earlier address still serves the site · bypasses {edge}";
            }
            else if (isCurrent && moved is not null)
            {
                (state, stateTone) = ("Current", Tone.Warn);
                rule = new RuleResult(FindingSeverity.Medium, moved);
                summary = $"Current IP · {moved}";
            }
            else if (isCurrent)
            {
                (state, stateTone) = ("Current", Tone.Good);
                rule = new RuleResult(FindingSeverity.Low, null);
                summary = edge is null ? "Current IP" : $"Current IP · behind {edge}";
            }
            else
            {
                (state, stateTone) = ("Previous", Tone.Neutral);
                rule = new RuleResult(FindingSeverity.Low, null);
                summary = address.LastSeen is { } last ? $"Previous IP · last seen {Date(last)}" : "Previous IP";
            }

            var lastSeen = isCurrent ? now : address.LastSeen;
            var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
            {
                ["ip"] = new(address.Ip, stateTone),
                ["location"] = new(place?.Location ?? "Unknown", Tone.Neutral),
                ["provider"] = new(place?.Network ?? "Unknown network", Tone.Neutral),
                ["firstSeen"] = new(address.FirstSeen is { } first ? Date(first) : "—", Tone.Neutral),
                ["lastSeen"] = new(lastSeen is { } l ? Date(l) : "—", Tone.Neutral),
                ["ipState"] = new(state, stateTone),
            };

            var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["host"] = [facts.Host],
                ["ipState"] = [isCurrent ? "Current" : "Previous"],
                ["country"] = [CountryOf(place)],
                ["exposure"] = [exposure is null ? "Not exposed" : "Exposed"],
            };

            var cards = new List<EvidenceCard> { AddressCard(address, place, isCurrent, lastSeen) };
            if (edge is not null && !isCurrent)
            {
                cards.Add(OriginCard(facts.Host, edge, exposure));
            }

            if (isCurrent && moved is not null)
            {
                cards.Add(new EvidenceCard("Hosting change", "Recent move", Tone.Warn, [moved], [], "Confirm the move was planned; an unexpected hosting change can mean a hijacked DNS record."));
            }

            outcomes.Add(new IpOutcome(address.Ip, rule, new FindingEvidence(summary, null, columns, cards, facets)));
        }

        return outcomes;
    }

    /// <summary>"Hosting moved from Germany (Hetzner) to India (Amazon)" when the current addresses' country or network differ from an address used in the last 30 days.</summary>
    internal static string? HostingMove(HostFacts facts, DateTimeOffset now)
    {
        var previous = facts.Addresses
            .Where(a => !facts.Current.Contains(a.Ip) && a.LastSeen is { } last && now - last <= RecentChange)
            .OrderByDescending(a => a.LastSeen)
            .Select(a => facts.Places.GetValueOrDefault(a.Ip))
            .FirstOrDefault(p => p?.CountryCode is not null || p?.Network is not null);
        var current = facts.Current.Select(ip => facts.Places.GetValueOrDefault(ip)).OfType<IpPlace>().ToList();
        if (previous is null || current.Count == 0)
        {
            return null;
        }

        var sameCountry = previous.CountryCode is null || current.Any(c => string.Equals(c.CountryCode, previous.CountryCode, StringComparison.OrdinalIgnoreCase));
        var sameNetwork = previous.Network is null || current.Any(c => string.Equals(c.Network, previous.Network, StringComparison.OrdinalIgnoreCase));
        if (sameCountry && sameNetwork)
        {
            return null;
        }

        var to = current[0];
        return $"Hosting moved from {Describe(previous)} to {Describe(to)}";
    }

    private static string Describe(IpPlace place) =>
        place.Network is null ? place.Location ?? "unknown" : $"{place.Location ?? "unknown"} ({OutboundSafety.CleanText(place.Network, 40)})";

    private static string CountryOf(IpPlace? place) =>
        place?.Location is { } location ? location.Split(", ")[^1] : "Unknown";

    private static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static EvidenceCard AddressCard(IpHistory address, IpPlace? place, bool isCurrent, DateTimeOffset? lastSeen)
    {
        var lines = new List<string>
        {
            isCurrent ? "In use now: both resolvers return this address." : "No longer returned by DNS.",
            $"First seen {(address.FirstSeen is { } f ? Date(f) : "unknown")} · last seen {(lastSeen is { } l ? Date(l) : "unknown")}",
            $"Sources: {string.Join(", ", address.Sources)}",
        };
        if (place is not null)
        {
            lines.Add($"Location: {place.Location ?? "unknown"}");
            lines.Add($"Network: {place.Network ?? "unknown"}{(place.Asn is { } asn ? $" ({asn})" : string.Empty)}");
        }
        else
        {
            lines.Add("Location: not looked up yet (next scan).");
        }

        return new EvidenceCard("IP address", isCurrent ? "Current" : "Previous", isCurrent ? Tone.Good : Tone.Neutral, lines, [address.Ip],
            isCurrent ? "No change indicated by this check." : "Make sure this address no longer runs your services, or restrict it to your CDN/WAF.");
    }

    private static EvidenceCard OriginCard(string host, string edge, string? exposure) =>
        exposure is null
            ? new EvidenceCard("Origin exposure", "Not exposed", Tone.Good,
                [$"{host} is behind {edge} today.", "This earlier address did not serve the site over HTTPS (or was not tested)."], [],
                "No change indicated by this check.")
            : new EvidenceCard("Origin exposure", "Exposed", Tone.Bad,
                [$"{host} is behind {edge} today, but this earlier address still answers for it.", exposure], [],
                $"Allow inbound web traffic on this server only from {edge}'s address ranges, or move the origin to a new, unpublished address.");
}

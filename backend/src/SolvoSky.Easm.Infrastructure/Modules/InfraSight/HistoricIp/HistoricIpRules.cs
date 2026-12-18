using System.Globalization;
using System.Net;
using System.Net.Sockets;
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

/// <summary>One row of the IP history table in the details dialog (dates yyyy-MM-dd, UTC).</summary>
internal sealed record IpTrackingAddress(
    string Ip,
    string Version,
    string Location,
    string? Asn,
    string Network,
    string? FirstSeen,
    string? LastSeen,
    string Status,
    string Tone,
    IReadOnlyList<string> Sources);

/// <summary>
/// Summary cards of the details dialog: the host's current address and what changed – including its earlier location
/// and the day the location changed (location tracking), when it did.
/// </summary>
internal sealed record IpTrackingProfile(
    string CurrentIp,
    string? PreviousIp,
    string IpVersion,
    string Asn,
    string Network,
    string Location,
    string? FirstSeen,
    string? LastChanged,
    int TotalIps,
    string? Edge,
    string? PreviousLocation = null,
    string? LocationChanged = null);

/// <summary>A host name that pointed to an IP address identifier (passive DNS), dates yyyy-MM-dd.</summary>
internal sealed record IpTrackingHostname(string Host, string? FirstSeen, string? LastSeen);

/// <summary>
/// Evidence of one IP Tracking row (one per host, or per IP address identifier): the shared columns / checks /
/// facets plus the profile and the address history the details dialog shows. <see cref="Kind"/>: "host" or
/// "address"; an address row also lists the host names seen on it.
/// </summary>
internal sealed record IpTrackingEvidence(
    string Summary,
    string? Grade,
    IReadOnlyDictionary<string, CellValue> Columns,
    IReadOnlyList<EvidenceCard> Checks,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Facets,
    IpTrackingProfile Profile,
    IReadOnlyList<IpTrackingAddress> Addresses,
    string Kind = "host",
    IReadOnlyList<IpTrackingHostname>? Hostnames = null,
    IReadOnlyList<IpTrackingChange>? Changes = null);

internal sealed record HostOutcome(RuleResult Rule, IpTrackingEvidence Evidence);

/// <summary>
/// IP Tracking: one result per host with its current address. Severity: an earlier address that still serves the
/// site behind today's CDN/WAF (origin exposed) High; the current address on a new country or network since an
/// address used in the last 30 days (hosting moved) Medium; everything else Low (tracking record).
/// </summary>
internal static partial class HistoricIpRules
{
    public const string Current = "Current";
    public const string Historical = "Historical";
    public const string Exposed = "Origin exposed";

    private const int MaxHostnames = 50;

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

        // Proxied through Cloudflare without a CNAME: known by Cloudflare's published address ranges, also when the
        // location lookup has no network name (lookups off or rate-limited).
        if (facts.Current.Count > 0 && facts.Current.All(ip => IPAddress.TryParse(ip, out var address) && EdgeNetworks.IsEdgeAddress(address)))
        {
            return "Cloudflare";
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

    /// <summary>
    /// The host's single result: current address in the columns, every address in the history, and the earlier
    /// location when it changed (<paramref name="earlier"/>: what the previous scan stored).
    /// </summary>
    public static HostOutcome Evaluate(HostFacts facts, IReadOnlyDictionary<string, string> exposed, DateTimeOffset now, LocationTrail? earlier = null)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(exposed);
        var edge = EdgeProvider(facts);
        var moved = HostingMove(facts, now);

        // Current first (IPv4 before IPv6), then the most recently used.
        var ordered = facts.Addresses
            .OrderByDescending(a => facts.Current.Contains(a.Ip))
            .ThenBy(a => VersionOf(a.Ip) == "IPv4" ? 0 : 1)
            .ThenByDescending(a => a.LastSeen)
            .ToList();
        var current = ordered.Where(a => facts.Current.Contains(a.Ip)).ToList();
        var previous = ordered.Where(a => !facts.Current.Contains(a.Ip)).ToList();
        var exposedIps = previous.Where(a => exposed.ContainsKey(a.Ip)).Select(a => a.Ip).ToList();

        var history = ordered.Select(a => Row(a, facts, exposed, now)).ToList();
        var primary = current.FirstOrDefault();
        var place = primary is null ? null : facts.Places.GetValueOrDefault(primary.Ip);
        var lastPrevious = previous.FirstOrDefault();
        var lastChanged = previous.Count == 0 ? null : primary?.FirstSeen is { } since ? Date(since) : lastPrevious?.LastSeen is { } left ? Date(left) : null;
        var (previousLocation, locationChanged) = LocationTracking.Track(
            place?.Location,
            earlier,
            lastPrevious is null ? null : facts.Places.GetValueOrDefault(lastPrevious.Ip)?.Location,
            lastChanged,
            DateOnly.FromDateTime(now.UtcDateTime));

        RuleResult rule;
        string summary;
        if (exposedIps.Count > 0)
        {
            rule = new RuleResult(FindingSeverity.High, $"Origin still reachable behind {edge}");
            summary = $"Origin exposed · {string.Join(", ", exposedIps)} bypasses {edge}";
        }
        else if (moved is not null)
        {
            rule = new RuleResult(FindingSeverity.Medium, moved);
            summary = moved;
        }
        else
        {
            rule = new RuleResult(FindingSeverity.Low, null);
            summary = primary is null
                ? $"Not resolving now · {previous.Count} earlier IP{(previous.Count == 1 ? string.Empty : "s")}"
                : edge is not null
                    ? $"Behind {edge} · {ordered.Count} IP{(ordered.Count == 1 ? string.Empty : "s")} seen"
                    : previous.Count == 0
                        ? "No IP change recorded"
                        : $"{ordered.Count} IPs seen · last change {(primary.FirstSeen is { } changed ? Date(changed) : "unknown")}";
        }

        var ipText = primary is null
            ? "Not resolving"
            : current.Count > 1 ? $"{primary.Ip} +{current.Count - 1}" : primary.Ip;
        var versions = current.Select(a => VersionOf(a.Ip)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["ip"] = new(ipText, primary is null ? Tone.Warn : moved is not null ? Tone.Warn : Tone.Neutral),
            ["ipVersion"] = new(versions.Count == 0 ? "—" : string.Join(" + ", versions), Tone.Neutral),
            ["asn"] = new(place?.Asn ?? "Unknown", Tone.Neutral),
            ["provider"] = new(place?.Network ?? "Unknown network", Tone.Neutral),
            ["location"] = new(place?.Location ?? "Unknown", Tone.Neutral),
        };
        AddPreviousLocation(columns, previousLocation);
        var changes = ChangeLog.Next(
            earlier,
            primary?.Ip,
            place?.Location,
            lastPrevious?.Ip,
            lastChanged,
            previousLocation,
            locationChanged,
            DateOnly.FromDateTime(now.UtcDateTime));
        AddChanges(columns, changes, place?.CountryCode);

        var countries = current.Select(a => CountryOf(facts.Places.GetValueOrDefault(a.Ip))).Distinct(StringComparer.Ordinal).ToList();
        var networks = current.Select(a => facts.Places.GetValueOrDefault(a.Ip)?.Network ?? "Unknown").Distinct(StringComparer.Ordinal).ToList();
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["host"] = [facts.Host],
            ["country"] = countries.Count == 0 ? ["Unknown"] : countries,
            ["network"] = networks.Count == 0 ? ["Unknown"] : networks,
            ["ipChange"] = [moved is not null ? "Recently moved" : previous.Count > 0 ? "Changed before" : "No change"],
            ["exposure"] = [exposedIps.Count > 0 ? "Exposed" : "Not exposed"],
        };
        if (previous.Count > 0)
        {
            facets["previousIp"] = previous.Select(a => a.Ip).ToList();
        }

        var cards = new List<EvidenceCard>();
        foreach (var ip in exposedIps)
        {
            cards.Add(OriginCard(facts.Host, edge!, ip, exposed[ip]));
        }

        if (moved is not null)
        {
            cards.Add(new EvidenceCard("Hosting change", "Recent move", Tone.Warn, [moved], [],
                "Confirm the move was planned; an unexpected hosting change can mean a hijacked DNS record."));
        }

        if (edge is not null && exposedIps.Count == 0 && previous.Count > 0)
        {
            cards.Add(new EvidenceCard("Origin exposure", "Not exposed", Tone.Good,
                [$"{facts.Host} is behind {edge} today.", "No earlier address served the site over HTTPS (or none was tested)."], [],
                "No change indicated by this check."));
        }

        var profile = new IpTrackingProfile(
            primary?.Ip ?? "Not resolving",
            lastPrevious?.Ip,
            primary is null ? "—" : VersionOf(primary.Ip),
            place?.Asn ?? "Unknown",
            place?.Network ?? "Unknown network",
            place?.Location ?? "Unknown",
            ordered.Select(a => a.FirstSeen).Where(d => d is not null).Min() is { } first ? Date(first) : null,
            lastChanged,
            ordered.Count,
            edge,
            previousLocation,
            locationChanged);

        return new HostOutcome(rule, new IpTrackingEvidence(summary, null, columns, cards, facets, profile, history, Changes: changes));
    }

    private static IpTrackingAddress Row(IpHistory address, HostFacts facts, IReadOnlyDictionary<string, string> exposed, DateTimeOffset now)
    {
        var isCurrent = facts.Current.Contains(address.Ip);
        var place = facts.Places.GetValueOrDefault(address.Ip);
        var (status, tone) = isCurrent ? (Current, Tone.Good) : exposed.ContainsKey(address.Ip) ? (Exposed, Tone.Bad) : (Historical, Tone.Neutral);
        var lastSeen = isCurrent ? now : address.LastSeen;
        return new IpTrackingAddress(
            address.Ip,
            VersionOf(address.Ip),
            place?.Location ?? "Unknown",
            place?.Asn,
            place?.Network ?? "Unknown network",
            address.FirstSeen is { } first ? Date(first) : null,
            lastSeen is { } last ? Date(last) : null,
            status,
            tone,
            address.Sources);
    }

    /// <summary>
    /// IP address identifier: its network, ASN and location now, the host names passive DNS saw on it, and a change
    /// of network owner since the previous scan (the address was handed to someone else) as Medium.
    /// </summary>
    public static HostOutcome EvaluateAddress(
        string ip,
        IpPlace? place,
        IReadOnlyList<PassiveDnsRecord> hostnames,
        string? earlierNetwork,
        IReadOnlyList<string> sources,
        DateTimeOffset now,
        LocationTrail? earlier = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ip);
        ArgumentNullException.ThrowIfNull(hostnames);
        ArgumentNullException.ThrowIfNull(sources);
        var network = place?.Network;
        var changed = earlierNetwork is not null && network is not null && !string.Equals(earlierNetwork, network, StringComparison.OrdinalIgnoreCase)
            ? $"Network owner changed from {OutboundSafety.CleanText(earlierNetwork, 60)} to {OutboundSafety.CleanText(network, 60)}"
            : null;

        var names = hostnames
            .GroupBy(h => h.Host, StringComparer.Ordinal)
            .Select(g => new
            {
                Host = g.Key,
                First = g.Select(h => h.FirstSeen).Where(d => d is not null).Min(),
                Last = g.Select(h => h.LastSeen).Where(d => d is not null).Max(),
            })
            .OrderByDescending(h => h.Last)
            .ThenBy(h => h.Host, StringComparer.Ordinal)
            .Take(MaxHostnames)
            .ToList();
        var firstSeen = names.Select(h => h.First).Where(d => d is not null).Min();

        var rule = changed is null ? new RuleResult(FindingSeverity.Low, null) : new RuleResult(FindingSeverity.Medium, changed);
        var summary = changed
            ?? (names.Count == 0 ? "No host names recorded on this IP" : $"{names.Count} host name{(names.Count == 1 ? string.Empty : "s")} seen on this IP");

        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["ip"] = new(ip, changed is null ? Tone.Neutral : Tone.Warn),
            ["ipVersion"] = new(VersionOf(ip), Tone.Neutral),
            ["asn"] = new(place?.Asn ?? "Unknown", Tone.Neutral),
            ["provider"] = new(network ?? "Unknown network", Tone.Neutral),
            ["location"] = new(place?.Location ?? "Unknown", Tone.Neutral),
        };
        var (previousLocation, locationChanged) = LocationTracking.Track(place?.Location, earlier, null, null, DateOnly.FromDateTime(now.UtcDateTime));
        AddPreviousLocation(columns, previousLocation);

        // An IP address identifier keeps its address: only location changes are recorded.
        var changes = ChangeLog.Next(earlier, ip, place?.Location, null, null, previousLocation, locationChanged, DateOnly.FromDateTime(now.UtcDateTime));
        AddChanges(columns, changes, place?.CountryCode);
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["host"] = [ip],
            ["country"] = [CountryOf(place)],
            ["network"] = [network ?? "Unknown"],
            ["ipChange"] = [changed is null ? "No change" : "Recently moved"],
            ["exposure"] = ["Not exposed"],
        };

        var cards = new List<EvidenceCard>();
        if (changed is not null)
        {
            cards.Add(new EvidenceCard("Network change", "Owner changed", Tone.Warn, [changed], [ip],
                "Confirm the address is still yours; an address returned to the provider can be given to someone else."));
        }

        var row = new IpTrackingAddress(ip, VersionOf(ip), place?.Location ?? "Unknown", place?.Asn, network ?? "Unknown network",
            firstSeen is { } f ? Date(f) : null, Date(now), Current, Tone.Good, sources);
        var profile = new IpTrackingProfile(ip, null, VersionOf(ip), place?.Asn ?? "Unknown", network ?? "Unknown network",
            place?.Location ?? "Unknown", firstSeen is { } first ? Date(first) : null, null, 1, null, previousLocation, locationChanged);
        var hosts = names.Select(h => new IpTrackingHostname(h.Host, h.First is { } a ? Date(a) : null, h.Last is { } b ? Date(b) : null)).ToList();

        return new HostOutcome(rule, new IpTrackingEvidence(summary, null, columns, cards, facets, profile, [row], "address", hosts, changes));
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

    /// <summary>Second line under the Location column: where the row was located before the last change.</summary>
    private static void AddPreviousLocation(Dictionary<string, CellValue> columns, string? previousLocation)
    {
        if (previousLocation is not null)
        {
            columns["previousLocation"] = new($"Previously {OutboundSafety.CleanText(previousLocation, 80)}", Tone.Neutral);
        }
    }

    /// <summary>
    /// The Changes column ("2 changes": IP and location changes recorded so far) and the hosting country's ISO code
    /// for the Location flag (the location text stays as the flag's tooltip).
    /// </summary>
    private static void AddChanges(Dictionary<string, CellValue> columns, IReadOnlyList<IpTrackingChange> changes, string? countryCode)
    {
        columns["changes"] = new(ChangeLog.Label(changes.Count), changes.Count == 0 ? Tone.Neutral : Tone.Warn);
        if (countryCode is { Length: 2 } code && code.All(char.IsAsciiLetter))
        {
            columns["countryCode"] = new(code.ToUpperInvariant(), Tone.Neutral);
        }
    }

    internal static string VersionOf(string ip) =>
        IPAddress.TryParse(ip, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4";

    private static string Describe(IpPlace place) =>
        place.Network is null ? place.Location ?? "unknown" : $"{place.Location ?? "unknown"} ({OutboundSafety.CleanText(place.Network, 40)})";

    private static string CountryOf(IpPlace? place) =>
        place?.Location is { } location ? location.Split(", ")[^1] : "Unknown";

    private static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static EvidenceCard OriginCard(string host, string edge, string ip, string exposure) =>
        new("Origin exposure", "Exposed", Tone.Bad,
            [$"{host} is behind {edge} today, but the earlier address {ip} still answers for it.", exposure], [ip],
            $"Allow inbound web traffic on this server only from {edge}'s address ranges, or move the origin to a new, unpublished address.");
}
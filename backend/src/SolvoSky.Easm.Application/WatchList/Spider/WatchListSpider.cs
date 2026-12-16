using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList.Spider;

/// <summary>Kinds of nodes on the SpiderMap, from the organisation down to the network an IP is in.</summary>
public static class SpiderKinds
{
    public const string Identifier = "identifier";
    public const string Domain = "domain";
    public const string Subdomain = "subdomain";
    public const string Address = "ip";
    public const string Network = "asn";
}

/// <summary>
/// One node on the SpiderMap. <see cref="ChildrenTotal"/> is how many children exist; <see cref="Children"/> holds
/// those that were loaded (none on the first level, which only lists the identifiers). <see cref="IsNew"/> marks a
/// host still in its "new" period after discovery, or an IP seen only on such hosts; <see cref="LastScannedAt"/> is
/// set on identifiers.
/// </summary>
public sealed record SpiderNode(
    string Key,
    string Kind,
    string Label,
    string? Detail,
    WatchListAlertCounts Alerts,
    int ChildrenTotal,
    IReadOnlyList<SpiderNode> Children,
    bool IsNew = false,
    DateTimeOffset? LastScannedAt = null);

/// <summary>First level of the SpiderMap: the organisation and all of its identifiers, riskiest first.</summary>
public sealed record SpiderRootDto(string Organization, WatchListAlertCounts Alerts, IReadOnlyList<SpiderNode> Identifiers);

/// <summary>
/// Builds the SpiderMap (pure, unit-tested). The first level lists every identifier with its open alerts and how much
/// was found under it. Opening an identifier loads its branch: a domain fans out to the hosts found under it (main
/// domain first, then the riskiest subdomains), each host to its public IPs, and each IP to the network (ASN) it is
/// in; an IP identifier fans out straight to its network. Only live hosts are drawn; lists are capped so the map
/// stays readable, and the totals say how many there are in all.
/// </summary>
public static class WatchListSpider
{
    public const int MaxHosts = 80;
    public const int MaxAddressesPerHost = 12;

    public static SpiderRootDto Root(
        string organization,
        IReadOnlyList<WatchListTarget> targets,
        IReadOnlyList<WatchListHostRow> hosts,
        IReadOnlyList<WatchListAlertRow> alerts)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(alerts);
        var byRoot = hosts.Where(h => WatchListFootprint.IsLive(h.State)).ToLookup(h => h.RootDomain, StringComparer.Ordinal);

        var identifiers = targets
            .Select(t => new SpiderNode(
                t.Id.ToString(),
                SpiderKinds.Identifier,
                t.Value,
                t.Type,
                WatchListInsights.AlertsFor(t, alerts),
                FirstLevelCount(t, byRoot[t.Value]),
                [],
                false,
                t.LastScannedAt))
            .OrderByDescending(n => WatchListRisk.Rank(n.Alerts))
            .ThenByDescending(n => n.ChildrenTotal)
            .ThenBy(n => n.Label, StringComparer.Ordinal)
            .ToList();
        return new SpiderRootDto(organization, WatchListInsights.AlertsForAll(targets, alerts), identifiers);
    }

    public static SpiderNode Branch(
        WatchListTarget target,
        IReadOnlyList<WatchListHostRow> hosts,
        IReadOnlyList<WatchListAlertRow> alerts,
        IReadOnlyDictionary<string, WatchListLocation> locations)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(locations);
        var byValue = alerts.ToLookup(a => a.Value, StringComparer.Ordinal);

        IReadOnlyList<SpiderNode> children = [];
        var total = 0;
        if (WatchListFootprint.IsName(target.Type))
        {
            var all = HostNodes(target.Value, hosts, byValue, locations);
            total = all.Count;
            children = all.Take(MaxHosts).ToList();
        }
        else if (WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is { } ip
            && NetworkNode(locations.GetValueOrDefault(ip)) is { } network)
        {
            children = [network];
            total = 1;
        }

        return new SpiderNode(
            target.Id.ToString(),
            SpiderKinds.Identifier,
            target.Value,
            target.Type,
            WatchListInsights.AlertsFor(target, alerts),
            total,
            children,
            false,
            target.LastScannedAt);
    }

    /// <summary>Public IPs of every live host under a domain, so their networks can be looked up in one call.</summary>
    public static IReadOnlyList<string> AddressesOf(IEnumerable<WatchListHostRow> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        return hosts
            .Where(h => WatchListFootprint.IsLive(h.State))
            .SelectMany(h => h.Addresses)
            .Select(WatchListFootprint.PublicAddress)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>"AS13335" for a numeric ASN, the text as stored otherwise.</summary>
    public static string AsnLabel(string asn)
    {
        ArgumentNullException.ThrowIfNull(asn);
        var trimmed = asn.Trim();
        return trimmed.All(char.IsAsciiDigit) ? $"AS{trimmed}" : trimmed.ToUpperInvariant();
    }

    private static int FirstLevelCount(WatchListTarget target, IEnumerable<WatchListHostRow> own)
    {
        if (WatchListFootprint.IsName(target.Type))
        {
            return own.Select(h => h.Name).Distinct(StringComparer.Ordinal).Count();
        }

        return WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is not null ? 1 : 0;
    }

    private static List<SpiderNode> HostNodes(
        string root,
        IReadOnlyList<WatchListHostRow> hosts,
        ILookup<string, WatchListAlertRow> byValue,
        IReadOnlyDictionary<string, WatchListLocation> locations)
    {
        var own = hosts
            .Where(h => WatchListFootprint.IsLive(h.State) && string.Equals(h.RootDomain, root, StringComparison.Ordinal))
            .ToList();
        var newOnly = NewOnlyAddresses(own);

        return own
            .GroupBy(h => h.Name, StringComparer.Ordinal)
            .Select(g =>
            {
                var isMain = string.Equals(g.Key, root, StringComparison.Ordinal);
                var addresses = g
                    .SelectMany(h => h.Addresses)
                    .Select(WatchListFootprint.PublicAddress)
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Select(ip => AddressNode(ip, byValue, locations, newOnly.Contains(ip)))
                    .OrderByDescending(n => WatchListRisk.Rank(n.Alerts))
                    .ThenBy(n => n.Label, StringComparer.Ordinal)
                    .ToList();
                var alerts = Count(byValue[g.Key].Where(a => a.Kind != AssetKind.IpAddress));
                var detail = isMain ? "Main domain" : null;
                return new SpiderNode(
                    $"host:{g.Key}",
                    isMain ? SpiderKinds.Domain : SpiderKinds.Subdomain,
                    g.Key,
                    detail,
                    alerts,
                    addresses.Count,
                    addresses.Take(MaxAddressesPerHost).ToList(),
                    g.Any(h => h.State == AssetState.New));
            })
            .OrderBy(n => n.Kind == SpiderKinds.Domain ? 0 : 1)
            .ThenByDescending(n => WatchListRisk.Rank(n.Alerts))
            .ThenBy(n => n.Label, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Public IPs that only new hosts point at: found with this scan's new hosts.</summary>
    private static HashSet<string> NewOnlyAddresses(IEnumerable<WatchListHostRow> hosts) =>
        hosts
            .SelectMany(h => h.Addresses
                .Select(WatchListFootprint.PublicAddress)
                .OfType<string>()
                .Select(ip => (Ip: ip, IsNew: h.State == AssetState.New)))
            .GroupBy(x => x.Ip, StringComparer.Ordinal)
            .Where(g => g.All(x => x.IsNew))
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

    private static SpiderNode AddressNode(
        string ip,
        ILookup<string, WatchListAlertRow> byValue,
        IReadOnlyDictionary<string, WatchListLocation> locations,
        bool isNew)
    {
        var location = locations.GetValueOrDefault(ip);
        var network = NetworkNode(location);
        var detail = location?.Country ?? (location is null ? "Location not looked up yet" : null);
        return new SpiderNode(
            $"ip:{ip}",
            SpiderKinds.Address,
            ip,
            detail,
            Count(byValue[ip].Where(a => a.Kind == AssetKind.IpAddress)),
            network is null ? 0 : 1,
            network is null ? [] : [network],
            isNew);
    }

    private static SpiderNode? NetworkNode(WatchListLocation? location)
    {
        if (location?.Asn is not { Length: > 0 } asn)
        {
            return null;
        }

        var place = string.Join(", ", new[] { location.City, location.Country }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var detail = string.Join(" · ", new[] { location.Network, place }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new SpiderNode($"asn:{asn}", SpiderKinds.Network, AsnLabel(asn), detail.Length == 0 ? null : detail, WatchListAlertCounts.None, 0, []);
    }

    private static WatchListAlertCounts Count(IEnumerable<WatchListAlertRow> rows) =>
        WatchListAlertCounts.From(rows.DistinctBy(r => r.FindingId).Select(r => r.Severity));
}
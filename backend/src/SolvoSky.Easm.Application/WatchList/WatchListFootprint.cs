using System.Net;
using System.Net.Sockets;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>An address and the hosts that point at it (before its location is added).</summary>
public sealed record WatchListAddressGroup(string Ip, string Version, IReadOnlyList<string> Hosts, DateTimeOffset? LastSeenAt);

/// <summary>Counts shown in a Watch List row: live subdomains and public IP addresses found under the identifier.</summary>
public sealed record WatchListCounts(int? Subdomains, int? Addresses);

/// <summary>
/// What the scans found under the Watch List identifiers, worked out from the stored assets. Pure functions (no
/// database), so every rule is unit-tested. Rules: a subdomain is a host name below the identifier (not the
/// identifier itself); only live hosts (New or Active) count and give addresses; only public addresses are shown.
/// </summary>
public static class WatchListFootprint
{
    public const string DomainType = "domain";
    public const string SubdomainType = "subdomain";
    public const string AddressType = "ip-address";

    /// <summary>Hosts listed per address in tables and exports (the count is always complete).</summary>
    public const int MaxHostsListed = 10;

    /// <summary>Domain and subdomain identifiers: subdomains and addresses are found under their name.</summary>
    public static bool IsName(string type) => type is DomainType or SubdomainType;

    public static bool IsAddress(string type) => type == AddressType;

    public static bool IsLive(AssetState state) => state != AssetState.Inactive;

    public static bool IsSubdomainOf(WatchListHostRow host, string root)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Kind == AssetKind.Subdomain && !string.Equals(host.Name, root, StringComparison.Ordinal);
    }

    /// <summary>Canonical text of a public address, or null for text that is not one (private, reserved, invalid).</summary>
    public static string? PublicAddress(string? raw) =>
        IPAddress.TryParse(raw, out var address) && IpRanges.IsPublic(address) ? address.ToString() : null;

    public static string Version(string ip) =>
        IPAddress.TryParse(ip, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4";

    /// <summary>Row counts for one identifier. Types that are not scanned for hosts get none.</summary>
    public static WatchListCounts CountsFor(WatchListTarget target, IEnumerable<WatchListHostRow> hosts)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(hosts);
        if (IsAddress(target.Type))
        {
            return new WatchListCounts(null, PublicAddress(target.Value) is null ? 0 : 1);
        }

        if (!IsName(target.Type))
        {
            return new WatchListCounts(null, null);
        }

        var own = hosts.Where(h => h.RootDomain == target.Value && IsLive(h.State)).ToList();
        var subdomains = own.Where(h => IsSubdomainOf(h, target.Value)).Select(h => h.Name).Distinct(StringComparer.Ordinal).Count();
        return new WatchListCounts(subdomains, Group(own).Count);
    }

    /// <summary>Cards at the top of the page. <paramref name="hosts"/> includes inactive hosts.</summary>
    public static WatchListSummaryDto Summarise(IReadOnlyList<WatchListTarget> targets, IReadOnlyList<WatchListHostRow> hosts)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(hosts);
        var roots = targets.Where(t => IsName(t.Type)).Select(t => t.Value).ToHashSet(StringComparer.Ordinal);
        var subdomains = hosts
            .Where(h => roots.Contains(h.RootDomain) && IsSubdomainOf(h, h.RootDomain))
            .GroupBy(h => h.Name, StringComparer.Ordinal)
            .Select(g => g.OrderBy(h => h.State == AssetState.Inactive ? 1 : 0).First())
            .ToList();

        var addresses = Group(hosts.Where(h => roots.Contains(h.RootDomain) && IsLive(h.State)))
            .Select(g => g.Ip)
            .Concat(targets.Where(t => IsAddress(t.Type)).Select(t => PublicAddress(t.Value)).OfType<string>())
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new WatchListSummaryDto(
            targets.Count,
            targets.Count(t => t.Status == VerificationStatus.Verified),
            targets.Count(t => t.Status == VerificationStatus.Pending),
            targets.Count(t => t.Status == VerificationStatus.Rejected),
            subdomains.Count(h => IsLive(h.State)),
            subdomains.Count(h => h.State == AssetState.New),
            subdomains.Count(h => h.State == AssetState.Inactive),
            addresses,
            WatchListGroups.Count(targets.Select(t => t.Type)));
    }

    /// <summary>One group per public address of the given hosts (live ones only), hosts sorted by name.</summary>
    public static IReadOnlyList<WatchListAddressGroup> Group(IEnumerable<WatchListHostRow> hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        var byAddress = new Dictionary<string, (SortedSet<string> Hosts, DateTimeOffset LastSeen)>(StringComparer.Ordinal);
        foreach (var host in hosts.Where(h => IsLive(h.State)))
        {
            foreach (var ip in host.Addresses.Select(PublicAddress).OfType<string>())
            {
                if (!byAddress.TryGetValue(ip, out var entry))
                {
                    entry = (new SortedSet<string>(StringComparer.Ordinal), host.LastSeenAt);
                }

                entry.Hosts.Add(host.Name);
                byAddress[ip] = (entry.Hosts, host.LastSeenAt > entry.LastSeen ? host.LastSeenAt : entry.LastSeen);
            }
        }

        return byAddress
            .Select(p => new WatchListAddressGroup(p.Key, Version(p.Key), [.. p.Value.Hosts], p.Value.LastSeen))
            .ToList();
    }

    /// <summary>The group of an IP address identifier: the address itself and the organisation's hosts on it.</summary>
    public static WatchListAddressGroup? GroupForAddress(string value, IEnumerable<WatchListHostRow> hostsOnAddress)
    {
        ArgumentNullException.ThrowIfNull(hostsOnAddress);
        if (PublicAddress(value) is not { } ip)
        {
            return null;
        }

        var live = hostsOnAddress.Where(h => IsLive(h.State)).ToList();
        var hosts = live.Select(h => h.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        DateTimeOffset? lastSeen = live.Count == 0 ? null : live.Max(h => h.LastSeenAt);
        return new WatchListAddressGroup(ip, Version(ip), hosts, lastSeen);
    }

    /// <summary>Search (address or any host, case-insensitive) and sort ("ip" in numeric order, or "hosts").</summary>
    public static IReadOnlyList<WatchListAddressGroup> Filter(IEnumerable<WatchListAddressGroup> groups, string? search, string? sort)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var text = search?.Trim();
        var matching = string.IsNullOrEmpty(text)
            ? groups
            : groups.Where(g => g.Ip.Contains(text, StringComparison.OrdinalIgnoreCase)
                || g.Hosts.Any(h => h.Contains(text, StringComparison.OrdinalIgnoreCase)));

        var descending = sort?.StartsWith('-') == true;
        var field = sort?.TrimStart('-', '+');
        var ordered = string.Equals(field, "hosts", StringComparison.OrdinalIgnoreCase)
            ? (descending ? matching.OrderByDescending(g => g.Hosts.Count) : matching.OrderBy(g => g.Hosts.Count)).ThenBy(g => g, IpOrder.Instance)
            : descending ? matching.OrderByDescending(g => g, IpOrder.Instance) : matching.OrderBy(g => g, IpOrder.Instance);
        return ordered.ToList();
    }

    public static WatchListAddressDto ToDto(WatchListAddressGroup group, WatchListLocation? location)
    {
        ArgumentNullException.ThrowIfNull(group);
        return new WatchListAddressDto(
            group.Ip,
            group.Version,
            group.Hosts.Count,
            group.Hosts.Take(MaxHostsListed).ToList(),
            location?.Asn,
            location?.Network,
            location?.Country,
            location?.City,
            group.LastSeenAt);
    }

    /// <summary>IPv4 before IPv6, then by the address bytes (10.0.0.9 before 10.0.0.10).</summary>
    private sealed class IpOrder : IComparer<WatchListAddressGroup>
    {
        public static readonly IpOrder Instance = new();

        public int Compare(WatchListAddressGroup? x, WatchListAddressGroup? y)
        {
            var a = Bytes(x?.Ip);
            var b = Bytes(y?.Ip);
            var byLength = a.Length.CompareTo(b.Length);
            return byLength != 0 ? byLength : a.AsSpan().SequenceCompareTo(b);
        }

        private static byte[] Bytes(string? ip) => IPAddress.TryParse(ip, out var address) ? address.GetAddressBytes() : [];
    }
}
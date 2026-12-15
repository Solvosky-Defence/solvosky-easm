using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.WatchList;

// Customer Watch List (SRS FR-WL-01): read-only for Org Admins and Security Analysts. Every handler needs an
// organisation in the token; another organisation's identifier is "not found" (404), never 403 (SEC-AZ-05).

internal static class WatchListLimits
{
    /// <summary>Identifiers read for the summary and exports (far above any subscription's allowance).</summary>
    public const int MaxTargets = 5_000;

    /// <summary>Hosts listed on one IP address identifier.</summary>
    public const int MaxHostsOnAddress = 1_000;
}

public sealed class GetWatchListSummaryHandler(WorkspaceContext context, IWatchListQueries queries, IClock clock)
{
    public async Task<WatchListSummaryDto> HandleAsync(CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: true, cancellationToken);

        var ips = WatchListFootprint.Group(hosts).Select(g => g.Ip)
            .Concat(targets.Where(t => WatchListFootprint.IsAddress(t.Type)).Select(t => WatchListFootprint.PublicAddress(t.Value)).OfType<string>())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var locations = ips.Count == 0 ? new Dictionary<string, WatchListLocation>() : await queries.GetLocationsAsync(ips, cancellationToken);
        var (networks, countries) = WatchListInsights.Locations(ips, locations);
        IReadOnlyList<WatchListAlertRow> alerts = targets.Count == 0 ? [] : await queries.ListOpenAlertsAsync(targets, cancellationToken);

        return WatchListFootprint.Summarise(targets, hosts) with
        {
            SubdomainsListed = WatchListFoundSubdomains.Build(targets, hosts).Count,
            LastScanAt = targets.Max(t => t.LastScannedAt),
            OpenAlerts = WatchListInsights.AlertsForAll(targets, alerts),
            Discovery = WatchListInsights.Discovery(hosts, IstCalendar.Today(clock)),
            Networks = networks,
            Countries = countries,
        };
    }
}

public sealed class ListWatchListSubdomainsHandler(WorkspaceContext context, IWatchListQueries queries)
{
    public async Task<PagedResult<WatchListSubdomainDto>> HandleAsync(Guid id, WatchListSubdomainQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        context.RequireOrganizationId();
        var target = await queries.GetTargetAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
        var page = query.ToPageRequest();
        return WatchListFootprint.IsName(target.Type)
            ? await queries.ListSubdomainsAsync(target.Value, query, cancellationToken)
            : new PagedResult<WatchListSubdomainDto>([], page.Page, page.PageSize, 0);
    }
}

public sealed class ListWatchListAddressesHandler(WorkspaceContext context, IWatchListQueries queries)
{
    public async Task<PagedResult<WatchListAddressDto>> HandleAsync(Guid id, WatchListAddressQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        context.RequireOrganizationId();
        var target = await queries.GetTargetAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
        _ = SortSpec.Parse(query.Sort, WatchListAddressQuery.SortFields, "ip", tieBreaker: "ip"); // rejects unknown fields (400)

        var groups = await WatchListAddresses.LoadAsync(queries, [target], cancellationToken);
        var matching = WatchListFootprint.Filter(groups, query.Search, query.Sort);
        var page = query.ToPageRequest();
        var shown = matching.Skip(page.Skip).Take(page.PageSize).ToList();
        var locations = await queries.GetLocationsAsync(shown.Select(g => g.Ip).ToList(), cancellationToken);
        var items = shown.Select(g => WatchListFootprint.ToDto(g, locations.GetValueOrDefault(g.Ip))).ToList();
        return new PagedResult<WatchListAddressDto>(items, page.Page, page.PageSize, matching.Count);
    }
}

/// <summary>Address groups of identifiers: hosts under domain names, and the hosts on each IP address identifier.</summary>
internal static class WatchListAddresses
{
    public static async Task<IReadOnlyList<WatchListAddressGroup>> LoadAsync(IWatchListQueries queries, IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken)
    {
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: false, cancellationToken);
        var groups = WatchListFootprint.Group(hosts).ToDictionary(g => g.Ip, StringComparer.Ordinal);

        foreach (var target in targets.Where(t => WatchListFootprint.IsAddress(t.Type)))
        {
            if (WatchListFootprint.PublicAddress(target.Value) is not { } ip || groups.ContainsKey(ip))
            {
                continue;
            }

            var onAddress = await queries.ListHostsOnAddressAsync(ip, WatchListLimits.MaxHostsOnAddress, cancellationToken);
            if (WatchListFootprint.GroupForAddress(ip, onAddress) is { } group)
            {
                groups[ip] = group;
            }
        }

        return [.. groups.Values];
    }
}
using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;

namespace SolvoSky.Easm.Application.WatchList.Profile;

// Charts of one asset's detail page: its day-by-day totals and its attack-surface fan. Same builders as the
// AssetScope page, fed with only this identifier and what was found under it (tenant-filtered, 404 otherwise).

/// <summary>Hosts that belong on one asset's charts: everything under a domain, or the hosts on an IP address.</summary>
internal static class AssetHosts
{
    public const int MaxHostsOnAddress = 1_000;

    public static async Task<IReadOnlyList<WatchListHostRow>> LoadAsync(IWatchListQueries queries, WatchListTarget target, CancellationToken cancellationToken)
    {
        if (WatchListFootprint.IsName(target.Type))
        {
            return await queries.ListHostsAsync([target.Value], includeInactive: false, cancellationToken);
        }

        if (WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is { } ip)
        {
            return await queries.ListHostsOnAddressAsync(ip, MaxHostsOnAddress, cancellationToken);
        }

        return [];
    }
}

public sealed class GetWatchListAssetTrendsHandler(WatchListAssetLoader loader, IWatchListQueries queries, IClock clock)
{
    public async Task<WatchListTrendsDto> HandleAsync(Guid id, WatchListTrendsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        var hosts = await AssetHosts.LoadAsync(queries, target, cancellationToken);
        var alerts = await queries.ListOpenAlertsAsync([target], cancellationToken);
        return WatchListTrends.Build([target], hosts, alerts, IstCalendar.Today(clock), query.Days);
    }
}

public sealed class GetWatchListAssetGraphHandler(WatchListAssetLoader loader, IWatchListQueries queries)
{
    public async Task<WatchListGraphNode> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        var hosts = await AssetHosts.LoadAsync(queries, target, cancellationToken);
        var alerts = await queries.ListOpenAlertsAsync([target], cancellationToken);
        return WatchListGraph.Build([target], hosts, alerts).Identifiers[0];
    }
}
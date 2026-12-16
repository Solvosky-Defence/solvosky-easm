using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;

namespace SolvoSky.Easm.Application.WatchList.Profile;

// Day-by-day totals of one asset for the trends on its cards. Same builder as the AssetScope page, fed with only
// this identifier and what was found under it (tenant-filtered, 404 otherwise).

/// <summary>Hosts that belong on one asset's charts: everything under a domain, or the hosts on an IP address.</summary>
internal static class AssetHosts
{
    public const int MaxHostsOnAddress = 1_000;

    /// <summary>Hosts including inactive ones, so the trend shows when hosts went away.</summary>
    public static async Task<IReadOnlyList<WatchListHostRow>> LoadAsync(IWatchListQueries queries, WatchListTarget target, CancellationToken cancellationToken)
    {
        if (WatchListFootprint.IsName(target.Type))
        {
            return await queries.ListHostsAsync([target.Value], includeInactive: true, cancellationToken);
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
        var today = IstCalendar.Today(clock);
        var alerts = await WatchListTrends.LoadAlertsAsync(queries, [target], today, query.Days, cancellationToken);
        return WatchListTrends.Build([target], hosts, alerts, today, query.Days);
    }
}
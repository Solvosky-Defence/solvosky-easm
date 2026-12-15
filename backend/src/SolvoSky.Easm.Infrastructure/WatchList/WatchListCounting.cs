using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>Adds "subdomains found" and "IPs found" to Watch List rows (one asset query for the whole page).</summary>
internal static class WatchListCounting
{
    public static async Task<List<WatchListItemDto>> ApplyAsync(EasmDbContext db, IReadOnlyList<WatchListItemDto> items, CancellationToken cancellationToken)
    {
        var roots = items.Where(i => WatchListFootprint.IsName(i.Type)).Select(i => i.Value).ToList();
        var hosts = await WatchListHosts.UnderAsync(db, roots, includeInactive: false, cancellationToken).ConfigureAwait(false);
        var byRoot = hosts.ToLookup(h => h.RootDomain, StringComparer.Ordinal);
        var targets = items.Select(i => new WatchListTarget(i.Id, i.Type, i.Value, i.Status)).ToList();
        var alerts = await WatchListAlertRows.LoadAsync(db, targets, cancellationToken).ConfigureAwait(false);

        return items.Zip(targets, (i, target) =>
        {
            var counts = WatchListFootprint.CountsFor(target, byRoot[i.Value]);
            return i with
            {
                Subdomains = counts.Subdomains,
                Addresses = counts.Addresses,
                OpenAlerts = WatchListInsights.AlertsFor(target, alerts),
            };
        }).ToList();
    }
}
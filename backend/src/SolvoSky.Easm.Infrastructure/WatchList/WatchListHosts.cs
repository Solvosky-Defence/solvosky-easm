using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>Domain and subdomain assets of the current organisation (tenant filter), as Watch List host rows.</summary>
internal static class WatchListHosts
{
    /// <summary>Upper bound of hosts read in one call (far above a real attack surface; keeps memory bounded).</summary>
    public const int MaxHosts = 50_000;

    public static async Task<IReadOnlyList<WatchListHostRow>> UnderAsync(EasmDbContext db, IReadOnlyCollection<string> roots, bool includeInactive, CancellationToken cancellationToken)
    {
        var names = roots.Distinct(StringComparer.Ordinal).ToList();
        if (names.Count == 0)
        {
            return [];
        }

        return await db.Assets.AsNoTracking()
            .Where(a => names.Contains(a.RootDomain)
                && (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain)
                && (includeInactive || a.State != AssetState.Inactive))
            .OrderBy(a => a.RootDomain)
            .ThenBy(a => a.Value)
            .Take(MaxHosts)
            .Select(a => new WatchListHostRow(a.RootDomain, a.Kind, a.Value, a.State, a.Addresses, a.FirstSeenAt, a.LastSeenAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<WatchListHostRow>> OnAddressAsync(EasmDbContext db, string ip, int max, CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking()
            .Where(a => (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain) && a.Addresses.Contains(ip))
            .OrderBy(a => a.Value)
            .Take(max)
            .Select(a => new WatchListHostRow(a.RootDomain, a.Kind, a.Value, a.State, a.Addresses, a.FirstSeenAt, a.LastSeenAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
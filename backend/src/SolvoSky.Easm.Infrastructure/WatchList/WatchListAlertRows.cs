using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>
/// Open alerts (findings) of the current organisation (tenant filter) on assets found under the given identifiers:
/// by identifier, by registered root domain, or the IP address itself. Only ids, severity and asset keys are read.
/// </summary>
internal static class WatchListAlertRows
{
    /// <summary>Upper bound of alert rows read in one call (keeps memory bounded).</summary>
    public const int MaxRows = 50_000;

    public static async Task<IReadOnlyList<WatchListAlertRow>> LoadAsync(EasmDbContext db, IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
        {
            return [];
        }

        var ids = targets.Select(t => (Guid?)t.Id).ToList();
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        var ips = targets.Where(t => WatchListFootprint.IsAddress(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();

        return await db.Findings.AsNoTracking()
            .Where(f => f.Status == FindingStatus.Open)
            .Join(db.Assets.AsNoTracking(), f => f.AssetId, a => a.Id, (f, a) => new { f.Id, f.Severity, f.FirstSeenAt, a.IdentifierId, a.RootDomain, a.Kind, a.Value })
            .Where(x => ids.Contains(x.IdentifierId) || roots.Contains(x.RootDomain) || (x.Kind == AssetKind.IpAddress && ips.Contains(x.Value)))
            .Take(MaxRows)
            .Select(x => new WatchListAlertRow(x.Id, x.Severity, x.IdentifierId, x.RootDomain, x.Kind, x.Value, x.FirstSeenAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>
/// Alerts (findings) of the current organisation (tenant filter) on assets found under the given identifiers: by
/// identifier, by registered root domain, or the IP address itself. Only ids, severity, dates and asset keys are read.
/// </summary>
internal static class WatchListAlertRows
{
    /// <summary>Upper bound of alert rows read in one call (keeps memory bounded).</summary>
    public const int MaxRows = 50_000;

    /// <summary>Alerts that are open now.</summary>
    public static async Task<IReadOnlyList<WatchListAlertRow>> LoadAsync(EasmDbContext db, IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
        {
            return [];
        }

        return await Under(db, db.Findings.AsNoTracking().Where(f => f.Status == FindingStatus.Open), targets)
            .Take(MaxRows)
            .Select(x => new WatchListAlertRow(x.Id, x.Severity, x.IdentifierId, x.RootDomain, x.Kind, x.Value, x.FirstSeenAt, null))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Alerts closed at or after <paramref name="since"/>: closed by a person (status change time) or by the scanner
    /// (auto-resolved time), whichever is set.
    /// </summary>
    public static async Task<IReadOnlyList<WatchListAlertRow>> LoadClosedAsync(EasmDbContext db, IReadOnlyList<WatchListTarget> targets, DateTimeOffset since, CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
        {
            return [];
        }

        // Npgsql only writes UTC values to timestamptz columns; any other offset would fail the whole query.
        var from = since.ToUniversalTime();
        var closed = db.Findings.AsNoTracking()
            .Where(f => f.Status != FindingStatus.Open && (f.AutoResolvedAt ?? f.StatusChangedAt) != null && (f.AutoResolvedAt ?? f.StatusChangedAt) >= from);
        return await Under(db, closed, targets)
            .Take(MaxRows)
            .Select(x => new WatchListAlertRow(x.Id, x.Severity, x.IdentifierId, x.RootDomain, x.Kind, x.Value, x.FirstSeenAt, x.ClosedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>One alert joined with its asset (member-init so EF can keep filtering on it in SQL).</summary>
    private sealed class AlertOnAsset
    {
        public Guid Id { get; init; }

        public FindingSeverity Severity { get; init; }

        public DateTimeOffset FirstSeenAt { get; init; }

        public DateTimeOffset? ClosedAt { get; init; }

        public Guid? IdentifierId { get; init; }

        public string RootDomain { get; init; } = string.Empty;

        public AssetKind Kind { get; init; }

        public string Value { get; init; } = string.Empty;
    }

    private static IQueryable<AlertOnAsset> Under(EasmDbContext db, IQueryable<Finding> findings, IReadOnlyList<WatchListTarget> targets)
    {
        var ids = targets.Select(t => (Guid?)t.Id).ToList();
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        var ips = targets.Where(t => WatchListFootprint.IsAddress(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();

        return findings
            .Join(
                db.Assets.AsNoTracking(),
                f => f.AssetId,
                a => a.Id,
                (f, a) => new AlertOnAsset
                {
                    Id = f.Id,
                    Severity = f.Severity,
                    FirstSeenAt = f.FirstSeenAt,
                    ClosedAt = f.AutoResolvedAt ?? f.StatusChangedAt,
                    IdentifierId = a.IdentifierId,
                    RootDomain = a.RootDomain,
                    Kind = a.Kind,
                    Value = a.Value,
                })
            .Where(x => ids.Contains(x.IdentifierId) || roots.Contains(x.RootDomain) || (x.Kind == AssetKind.IpAddress && ips.Contains(x.Value)));
    }
}
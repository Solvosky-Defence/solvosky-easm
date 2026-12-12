using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Dashboard;

/// <summary>Insights rows (expiries, changes, open findings). Read through the tenant filter: current organisation only.</summary>
internal sealed partial class DashboardQueries
{
    /// <summary>Safety caps: the overview shows a handful of each, and counts.</summary>
    private const int MaxExpiryRows = 2_000;
    private const int MaxChangeRows = 200;
    private const int MaxOpenRows = 20_000;
    private const int MaxMomentRows = 50_000;

    public async Task<InsightsData> InsightsDataAsync(DateTimeOffset expiringBefore, DateTimeOffset expiredAfter, DateTimeOffset changedSince, CancellationToken cancellationToken)
    {
        var certificates = await db.Assets.AsNoTracking()
            .Where(a => a.State != AssetState.Inactive && a.TlsExpiresAt != null
                && a.TlsExpiresAt <= expiringBefore && a.TlsExpiresAt >= expiredAfter)
            .OrderBy(a => a.TlsExpiresAt)
            .Take(MaxExpiryRows)
            .Select(a => new { a.Value, ExpiresAt = a.TlsExpiresAt!.Value })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var domains = await db.WhoisRecords.AsNoTracking()
            .Where(w => w.ExpiresAt != null && w.ExpiresAt <= expiringBefore && w.ExpiresAt >= expiredAfter)
            .OrderBy(w => w.ExpiresAt)
            .Take(MaxExpiryRows)
            .Select(w => new { w.Domain, ExpiresAt = w.ExpiresAt!.Value })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var found = await (
            from f in db.Findings.AsNoTracking()
            join a in db.Assets.AsNoTracking() on f.AssetId equals a.Id
            where f.FirstSeenAt >= changedSince
            orderby f.FirstSeenAt descending
            select new { f.Id, f.Reference, f.Title, f.Severity, At = f.FirstSeenAt, f.ModuleCode, f.SubModuleCode, Asset = a.Value })
            .Take(MaxChangeRows)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var fixedRows = await (
            from f in db.Findings.AsNoTracking()
            join a in db.Assets.AsNoTracking() on f.AssetId equals a.Id
            where f.Status == FindingStatus.Fixed && (f.AutoResolvedAt ?? f.StatusChangedAt) >= changedSince
            orderby f.AutoResolvedAt ?? f.StatusChangedAt descending
            select new { f.Id, f.Reference, f.Title, f.Severity, At = (f.AutoResolvedAt ?? f.StatusChangedAt)!.Value, f.ModuleCode, f.SubModuleCode, Asset = a.Value })
            .Take(MaxChangeRows)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var open = await (
            from f in db.Findings.AsNoTracking()
            join a in db.Assets.AsNoTracking() on f.AssetId equals a.Id
            where f.Status == FindingStatus.Open
            select new { f.Id, f.Reference, f.Title, f.Severity, f.FirstSeenAt, f.ModuleCode, f.SubModuleCode, Asset = a.Value })
            .Take(MaxOpenRows)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Every finding found or fixed in the window (counts per day; only four small fields each).
        var foundMoments = await db.Findings.AsNoTracking()
            .Where(f => f.FirstSeenAt >= changedSince)
            .Select(f => new { f.ModuleCode, f.Severity, At = f.FirstSeenAt })
            .Take(MaxMomentRows)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var fixedMoments = await db.Findings.AsNoTracking()
            .Where(f => f.Status == FindingStatus.Fixed && (f.AutoResolvedAt ?? f.StatusChangedAt) >= changedSince)
            .Select(f => new { f.ModuleCode, f.Severity, At = (f.AutoResolvedAt ?? f.StatusChangedAt)!.Value })
            .Take(MaxMomentRows)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new InsightsData(
            certificates.Select(c => new ExpiryRow(ExpiryKind.Certificate, c.Value, c.ExpiresAt))
                .Concat(domains.Select(d => new ExpiryRow(ExpiryKind.Domain, d.Domain, d.ExpiresAt)))
                .ToList(),
            found.Select(f => new ChangeRow(f.Id, f.Reference, f.Title, f.Severity, false, f.At, f.ModuleCode, f.SubModuleCode, f.Asset))
                .Concat(fixedRows.Select(f => new ChangeRow(f.Id, f.Reference, f.Title, f.Severity, true, f.At, f.ModuleCode, f.SubModuleCode, f.Asset)))
                .ToList(),
            open.Select(f => new OpenFindingRow(f.Id, f.Reference, f.Title, f.Severity, f.FirstSeenAt, f.ModuleCode, f.SubModuleCode, f.Asset)).ToList(),
            foundMoments.Select(m => new ChangeMoment(m.ModuleCode, m.Severity, false, m.At))
                .Concat(fixedMoments.Select(m => new ChangeMoment(m.ModuleCode, m.Severity, true, m.At)))
                .ToList());
    }
}
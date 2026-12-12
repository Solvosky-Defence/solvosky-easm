using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Infrastructure.Dashboard;

/// <summary>Overview page numbers. Findings, scans and assets are read through the tenant filter (current organisation only).</summary>
internal sealed partial class DashboardQueries
{
    /// <summary>At most this many findings are read for the trend (a safety cap; the overview shows counts only).</summary>
    private const int MaxLives = 100_000;

    public async Task<OverviewData> OverviewDataAsync(DateTimeOffset since, int maxTopRisks, CancellationToken cancellationToken)
    {
        var open = await db.Findings.AsNoTracking()
            .Where(f => f.Status == FindingStatus.Open)
            .GroupBy(f => new { f.ModuleCode, f.Severity })
            .Select(g => new { g.Key.ModuleCode, g.Key.Severity, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var lastScans = await db.ScanJobs.AsNoTracking()
            .Where(s => (s.Status == ScanStatus.Succeeded || s.Status == ScanStatus.Partial) && s.FinishedAt != null)
            .GroupBy(s => s.ModuleCode)
            .Select(g => new { ModuleCode = g.Key, FinishedAt = g.Max(s => s.FinishedAt!.Value) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var assets = await db.Assets.AsNoTracking()
            .CountAsync(a => a.State != AssetState.Inactive, cancellationToken)
            .ConfigureAwait(false);

        // Every finding still open, or closed within the trend window: enough to know how many were open on each day.
        var lives = await db.Findings.AsNoTracking()
            .Where(f => f.Status == FindingStatus.Open || (f.AutoResolvedAt ?? f.StatusChangedAt) >= since)
            .Select(f => new
            {
                f.ModuleCode,
                f.Severity,
                f.FirstSeenAt,
                ClosedAt = f.Status == FindingStatus.Open ? null : f.AutoResolvedAt ?? f.StatusChangedAt,
                Fixed = f.Status == FindingStatus.Fixed,
            })
            .Take(MaxLives)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var top = await db.Findings.AsNoTracking()
            .Where(f => f.Status == FindingStatus.Open)
            .OrderByDescending(f => f.Severity)
            .ThenByDescending(f => f.LastSeenAt)
            .Take(maxTopRisks)
            .Select(f => new { f.Id, f.Reference, f.Title, f.Severity, f.ModuleCode, f.SubModuleCode, f.FirstSeenAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new OverviewData(
            open.Select(o => new OpenCountRow(o.ModuleCode, o.Severity, o.Count)).ToList(),
            lastScans.Select(s => new ModuleScanRow(s.ModuleCode, s.FinishedAt)).ToList(),
            assets,
            lives.Select(l => new FindingLife(l.ModuleCode, l.Severity, l.FirstSeenAt, l.ClosedAt, l.Fixed)).ToList(),
            top.Select(t => new TopRiskDto(t.Id, t.Reference, t.Title, t.Severity, t.ModuleCode, t.SubModuleCode, t.FirstSeenAt)).ToList());
    }
}
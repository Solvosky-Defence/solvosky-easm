using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.Scanning;

/// <summary>What the scan-history summary needs of one scan (no results, no alert data).</summary>
public sealed record ScanSummaryRow(
    string ModuleCode,
    ScanStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int FindingsOpened,
    int FindingsResolved);

/// <summary>Scans of one module of an organisation: how many, the latest one and the average run time.</summary>
public sealed record ModuleScanSummaryDto(
    string ModuleCode,
    int Scans,
    int Succeeded,
    int Failed,
    DateTimeOffset? LastScanAt,
    ScanStatus? LastStatus,
    int? AverageSeconds,
    int FindingsOpened,
    int FindingsResolved);

/// <summary>Scan history of one organisation for the CPanel (counts only, never alert details).</summary>
public sealed record ScanSummaryDto(
    int Total,
    int Succeeded,
    int Partial,
    int Failed,
    int Cancelled,
    int Skipped,
    int Active,
    int ThisMonth,
    DateTimeOffset? LastScanAt,
    IReadOnlyList<ModuleScanSummaryDto> Modules);

/// <summary>Builds <see cref="ScanSummaryDto"/> from scan rows. Pure function: easy to test, no database.</summary>
public static class ScanSummaryBuilder
{
    public static ScanSummaryDto Build(IReadOnlyCollection<ScanSummaryRow> rows, DateTimeOffset monthStart)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var modules = rows
            .GroupBy(r => r.ModuleCode, StringComparer.Ordinal)
            .Select(g =>
            {
                var latest = g.MaxBy(r => r.CreatedAt)!;
                var durations = g
                    .Where(r => r.StartedAt is not null && r.FinishedAt is not null && r.FinishedAt >= r.StartedAt)
                    .Select(r => (r.FinishedAt!.Value - r.StartedAt!.Value).TotalSeconds)
                    .ToList();
                return new ModuleScanSummaryDto(
                    g.Key,
                    g.Count(),
                    g.Count(r => r.Status == ScanStatus.Succeeded),
                    g.Count(r => r.Status == ScanStatus.Failed),
                    latest.CreatedAt,
                    latest.Status,
                    durations.Count == 0 ? null : (int)Math.Round(durations.Average()),
                    g.Sum(r => r.FindingsOpened),
                    g.Sum(r => r.FindingsResolved));
            })
            .OrderByDescending(m => m.LastScanAt)
            .ToList();

        return new ScanSummaryDto(
            rows.Count,
            rows.Count(r => r.Status == ScanStatus.Succeeded),
            rows.Count(r => r.Status == ScanStatus.Partial),
            rows.Count(r => r.Status == ScanStatus.Failed),
            rows.Count(r => r.Status == ScanStatus.Cancelled),
            rows.Count(r => r.Status == ScanStatus.Skipped),
            rows.Count(r => r.Status is ScanStatus.Queued or ScanStatus.Running),
            rows.Count(r => r.CreatedAt >= monthStart),
            rows.Count == 0 ? null : rows.Max(r => r.CreatedAt),
            modules);
    }
}
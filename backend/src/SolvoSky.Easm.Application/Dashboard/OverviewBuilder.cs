using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>
/// Turns the raw numbers into the overview, counting only the modules the organisation may open (its subscription).
/// A module – and the organisation – gets a rating only after a finished scan: "no findings" before any scan would
/// look like a perfect score.
/// </summary>
public static class OverviewBuilder
{
    public const int TrendDays = 30;
    public const int MaxTopRisks = 6;

    public static OverviewDto Build(IReadOnlyList<ModuleDto> modules, OverviewData data, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(data);
        var allowed = modules.Select(m => m.Code).ToHashSet(StringComparer.Ordinal);
        var openBy = data.Open
            .Where(r => allowed.Contains(r.ModuleCode))
            .GroupBy(r => r.ModuleCode, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => Counts(g), StringComparer.Ordinal);
        var scannedAt = data.LastScans
            .Where(s => allowed.Contains(s.ModuleCode))
            .GroupBy(s => s.ModuleCode, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Max(s => s.FinishedAt), StringComparer.Ordinal);

        var moduleRows = modules
            .Select(m =>
            {
                var open = openBy.GetValueOrDefault(m.Code) ?? SeverityCountsDto.None;
                var last = scannedAt.TryGetValue(m.Code, out var at) ? at : (DateTimeOffset?)null;
                return new ModulePostureDto(
                    m.Code,
                    m.Name,
                    m.Description,
                    m.IconKey,
                    m.RouteKey,
                    m.Status,
                    m.SubModules.OrderBy(s => s.DisplayOrder).FirstOrDefault()?.RouteKey,
                    last is null ? null : PostureScore.Rate(open, data.Assets),
                    open,
                    last);
            })
            .ToList();

        var total = openBy.Values.Aggregate(SeverityCountsDto.None, (sum, c) => sum.Add(c));
        var lives = data.Lives.Where(f => allowed.Contains(f.ModuleCode)).ToList();

        return new OverviewDto(
            scannedAt.Count == 0 ? null : PostureScore.Rate(total, data.Assets),
            total,
            data.Assets,
            lives.Count(f => f.FoundAt >= now.AddDays(-7)),
            lives.Count(f => f.Fixed && f.ClosedAt >= now.AddDays(-30)),
            scannedAt.Count == 0 ? null : scannedAt.Values.Max(),
            moduleRows,
            Trend(lives, now),
            data.TopRisks.Where(r => allowed.Contains(r.ModuleCode)).Take(MaxTopRisks).ToList());
    }

    private static SeverityCountsDto Counts(IEnumerable<OpenCountRow> rows)
    {
        var list = rows.ToList();
        int Of(FindingSeverity severity) => list.Where(r => r.Severity == severity).Sum(r => r.Count);
        return new SeverityCountsDto(Of(FindingSeverity.Critical), Of(FindingSeverity.High), Of(FindingSeverity.Medium), Of(FindingSeverity.Low));
    }

    /// <summary>
    /// One point per day, oldest first, ending today (UTC): found and fixed that day, and open at the end of the day
    /// (found by then and not closed by then). Severity is the finding's current one.
    /// </summary>
    private static List<TrendPointDto> Trend(List<FindingLife> lives, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var foundOn = lives.GroupBy(f => Day(f.FoundAt)).ToDictionary(g => g.Key, g => g.Count());
        var fixedOn = lives.Where(f => f.Fixed && f.ClosedAt is not null).GroupBy(f => Day(f.ClosedAt!.Value)).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, TrendDays)
            .Select(i => today.AddDays(i - TrendDays + 1))
            .Select(day =>
            {
                var open = lives.Where(f => Day(f.FoundAt) <= day && (f.ClosedAt is null || Day(f.ClosedAt.Value) > day)).ToList();
                return new TrendPointDto(
                    day,
                    foundOn.GetValueOrDefault(day),
                    fixedOn.GetValueOrDefault(day),
                    new SeverityCountsDto(
                        open.Count(f => f.Severity == FindingSeverity.Critical),
                        open.Count(f => f.Severity == FindingSeverity.High),
                        open.Count(f => f.Severity == FindingSeverity.Medium),
                        open.Count(f => f.Severity == FindingSeverity.Low)));
            })
            .ToList();
    }

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);
}
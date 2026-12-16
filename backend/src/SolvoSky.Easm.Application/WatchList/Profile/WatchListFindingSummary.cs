using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList.Profile;

/// <summary>How many findings of one module, open or not, at one severity (read from the database).</summary>
public sealed record WatchListFindingCountRow(string ModuleCode, bool Open, FindingSeverity Severity, int Count);

/// <summary>A module of the catalogue: its name, page and icon.</summary>
public sealed record WatchListModuleInfo(string Code, string Name, string RouteKey, string IconKey, int DisplayOrder);

/// <summary>Findings of one module on the asset: open ones by severity, and how many were resolved.</summary>
public sealed record WatchListModuleFindingsDto(
    string Code,
    string Name,
    string? RouteKey,
    string? IconKey,
    WatchListAlertCounts Open,
    int Resolved);

/// <summary>Findings tab summary: open findings by severity, resolved total, and the split per module.</summary>
public sealed record WatchListFindingSummaryDto(WatchListAlertCounts Open, int Resolved, IReadOnlyList<WatchListModuleFindingsDto> Modules);

/// <summary>
/// Builds the Findings tab summary (pure, unit-tested). Resolved means no longer open: fixed, accepted as a risk or
/// marked a false positive. Modules with the riskiest open findings come first, then those with the most resolved,
/// then catalogue order. A module code missing from the catalogue is still listed, under its code.
/// </summary>
public static class WatchListFindingSummary
{
    public static WatchListFindingSummaryDto Build(IReadOnlyList<WatchListFindingCountRow> rows, IReadOnlyList<WatchListModuleInfo> modules)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(modules);
        var catalogue = modules.ToDictionary(m => m.Code, StringComparer.Ordinal);

        var perModule = rows
            .GroupBy(r => r.ModuleCode, StringComparer.Ordinal)
            .Select(g =>
            {
                var info = catalogue.GetValueOrDefault(g.Key);
                return (
                    Order: info?.DisplayOrder ?? int.MaxValue,
                    Dto: new WatchListModuleFindingsDto(
                        g.Key,
                        info?.Name ?? g.Key,
                        info?.RouteKey,
                        info?.IconKey,
                        Counts(g.Where(r => r.Open)),
                        g.Where(r => !r.Open).Sum(r => r.Count)));
            })
            .OrderByDescending(m => WatchListRisk.Rank(m.Dto.Open))
            .ThenByDescending(m => m.Dto.Resolved)
            .ThenBy(m => m.Order)
            .ThenBy(m => m.Dto.Name, StringComparer.Ordinal)
            .Select(m => m.Dto)
            .ToList();

        return new WatchListFindingSummaryDto(Counts(rows.Where(r => r.Open)), rows.Where(r => !r.Open).Sum(r => r.Count), perModule);
    }

    private static WatchListAlertCounts Counts(IEnumerable<WatchListFindingCountRow> rows)
    {
        var list = rows.ToList();
        int Of(FindingSeverity severity) => list.Where(r => r.Severity == severity).Sum(r => r.Count);
        return new WatchListAlertCounts(Of(FindingSeverity.Critical), Of(FindingSeverity.High), Of(FindingSeverity.Medium), Of(FindingSeverity.Low));
    }
}

/// <summary>Findings tab summary of one asset (and everything found under it); another organisation's asset is 404.</summary>
public sealed class GetWatchListFindingSummaryHandler(WatchListAssetLoader loader, IWatchListProfileQueries profile)
{
    public async Task<WatchListFindingSummaryDto> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        var rows = await profile.CountFindingsByModuleAsync(target, cancellationToken);
        IReadOnlyList<WatchListModuleInfo> modules = rows.Count == 0 ? [] : await profile.ListModulesAsync(cancellationToken);
        return WatchListFindingSummary.Build(rows, modules);
    }
}
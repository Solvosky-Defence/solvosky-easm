using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary><c>GET /findings</c>: the triage queue, one page, with module names and risk.</summary>
public sealed class ListFindingQueueHandler(FindingQueueAccess access, IFindingQueueQueries queries, IClock clock)
{
    public async Task<PagedResult<FindingQueueItemDto>> HandleAsync(FindingQueueQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var catalog = await access.CatalogAsync(cancellationToken);
        var now = clock.UtcNow;
        var filter = FindingQueueFilters.Build(query, catalog, access.UserId, now);
        var page = await queries.ListAsync(filter, query.ToPageRequest(), cancellationToken);
        return new PagedResult<FindingQueueItemDto>(
            page.Items.Select(r => FindingQueueItems.Shape(r, catalog, now)).ToList(),
            page.Page,
            page.PageSize,
            page.TotalCount);
    }
}

/// <summary><c>GET /findings/summary</c>: open findings per severity and module, mine and unassigned.</summary>
public sealed class GetFindingQueueSummaryHandler(FindingQueueAccess access, IFindingQueueQueries queries)
{
    public async Task<FindingQueueSummaryDto> HandleAsync(CancellationToken cancellationToken)
    {
        var catalog = await access.CatalogAsync(cancellationToken);
        var counts = await queries.CountOpenAsync(catalog.AllowedChecks, cancellationToken);
        var (mine, nobody) = await queries.CountAssignmentsAsync(catalog.AllowedChecks, access.UserId, cancellationToken);
        return FindingQueueItems.Summary(catalog, counts, mine, nobody);
    }
}

/// <summary><c>GET /findings/assignees</c>: who a finding can be given to (active Org Admins and Analysts).</summary>
public sealed class ListFindingAssigneesHandler(FindingQueueAccess access, IFindingQueueQueries queries)
{
    public Task<IReadOnlyList<FindingAssigneeDto>> HandleAsync(CancellationToken cancellationToken) =>
        queries.ListAssigneesAsync(access.OrganizationId, cancellationToken);
}

/// <summary>Shaping of queue rows and the summary (pure, unit-tested).</summary>
public static class FindingQueueItems
{
    public static FindingQueueItemDto Shape(FindingQueueRow row, FindingQueueCatalog catalog, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(catalog);
        return new FindingQueueItemDto(
            row.Id,
            row.Reference,
            row.Title,
            row.Note,
            row.ModuleCode,
            catalog.ModuleName(row.ModuleCode),
            row.SubModuleCode,
            catalog.SubModuleName(row.ModuleCode, row.SubModuleCode),
            row.Severity,
            FindingRisk.Score(row.Severity, row.Status, row.LastSeenAt, now),
            row.AssetValue,
            row.Location,
            row.FirstSeenAt,
            row.LastSeenAt,
            row.Status,
            row.AssigneeId,
            row.AssigneeName,
            row.Comments);
    }

    public static FindingQueueSummaryDto Summary(FindingQueueCatalog catalog, IReadOnlyList<FindingQueueCountRow> counts, int mine, int nobody)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(counts);
        int Of(FindingSeverity severity) => counts.Where(c => c.Severity == severity).Sum(c => c.Count);
        var open = new FindingQueueSeverityCounts(
            Of(FindingSeverity.Critical),
            Of(FindingSeverity.High),
            Of(FindingSeverity.Medium),
            Of(FindingSeverity.Low),
            counts.Sum(c => c.Count));
        var modules = catalog.Modules
            .Select(m => new FindingQueueModuleDto(
                m.Code,
                m.Name,
                counts.Where(c => c.ModuleCode == m.Code).Sum(c => c.Count),
                m.SubModules.OrderBy(s => s.DisplayOrder).Select(s => new FindingQueueSubModuleDto(s.Code, s.Name)).ToList()))
            .ToList();
        return new FindingQueueSummaryDto(open, mine, nobody, modules);
    }
}
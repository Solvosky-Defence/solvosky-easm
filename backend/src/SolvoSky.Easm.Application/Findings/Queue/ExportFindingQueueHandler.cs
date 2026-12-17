using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary>
/// <c>GET /findings/export</c>: the filtered queue as CSV or PDF (at most <see cref="ReportExporter.MaxRows"/> rows),
/// same order as the page. CSV cells are formula-injection safe (ReportCsv); PDF cells are plain text.
/// </summary>
public sealed class ExportFindingQueueHandler(
    FindingQueueAccess access,
    IFindingQueueQueries queries,
    ReportExporter exporter,
    IClock clock)
{
    public static readonly string[] Headers =
        ["Alert ID", "Finding", "Module", "Severity", "Risk", "Asset", "Location", "Last seen (IST)", "Status", "Assignee"];

    public async Task<ExportFile> HandleAsync(FindingQueueQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var catalog = await access.CatalogAsync(cancellationToken);
        var now = clock.UtcNow;
        var filter = FindingQueueFilters.Build(query, catalog, access.UserId, now);
        var rows = await queries.ExportAsync(filter, ReportExporter.MaxRows, cancellationToken);
        var items = rows.Select(r => FindingQueueItems.Shape(r, catalog, now)).ToList();

        var table = new ReportTable(
            "Findings",
            Details(query, catalog, items.Count),
            Headers,
            items.Select(Cells).ToList());
        return exporter.Create(table, query.Format, "findings");
    }

    public static IReadOnlyList<string> Cells(FindingQueueItemDto item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return
        [
            item.Reference,
            item.Note is null ? item.Title : $"{item.Title} – {item.Note}",
            $"{item.ModuleName} / {item.SubModuleName}",
            item.Severity.ToString(),
            item.Status == FindingStatus.Open ? item.Risk.ToString(System.Globalization.CultureInfo.InvariantCulture) : "–",
            item.Asset,
            item.Location ?? string.Empty,
            ReportText.IstDateTime(item.LastSeenAt),
            FindingColumns.StatusLabel(item.Status),
            item.AssigneeName ?? "Unassigned",
        ];
    }

    /// <summary>Lines under the title: the filters in words, and how many rows.</summary>
    public static IReadOnlyList<string> Details(FindingQueueQuery query, FindingQueueCatalog catalog, int rows)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(catalog);
        var filters = new List<string>();
        if (query.Ids is { Length: > 0 })
        {
            filters.Add("Selected findings");
        }

        if (query.Module is { } module)
        {
            filters.Add(query.SubModule is { } sub ? catalog.SubModuleName(module, sub) : catalog.ModuleName(module));
        }

        if (query.Severity is { } severity)
        {
            filters.Add(severity.ToString());
        }

        if (query.Status is { } status)
        {
            filters.Add(FindingColumns.StatusLabel(status));
        }

        if (query.Assignee is { } assignee)
        {
            filters.Add(assignee switch
            {
                FindingQueueQuery.AssignedToMe => "Assigned to me",
                FindingQueueQuery.Unassigned => "Unassigned",
                _ => "One assignee",
            });
        }

        if (query.Days is { } days)
        {
            filters.Add(days == 1 ? "Seen in the last 24 hours" : $"Seen in the last {days} days");
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            filters.Add($"Search: {query.Search.Trim()}");
        }

        return
        [
            filters.Count == 0 ? "All findings" : string.Join(" · ", filters),
            rows >= ReportExporter.MaxRows ? $"{ReportText.Rows(rows)} (limit reached – narrow the filters)" : ReportText.Rows(rows),
        ];
    }
}
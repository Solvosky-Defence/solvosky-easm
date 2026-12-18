using System.Globalization;
using System.Text;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>
/// Gate for every findings use case: an organisation is selected (from the token), the module is part of its
/// subscription (403 module_disabled) and the sub-module belongs to the module (404).
/// </summary>
public sealed class FindingAccess(WorkspaceContext context, ModuleAccess moduleAccess)
{
    public async Task<(string Module, string SubModule)> EnsureAsync(string moduleCode, string subModuleCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subModuleCode);
        context.RequireOrganizationId();
        var module = await moduleAccess.EnsureEnabledAsync(moduleCode, cancellationToken);
        var sub = subModuleCode.Trim().ToLowerInvariant();
        return module.SubModules.Any(s => s.Code == sub) ? (module.Code, sub) : throw new NotFoundException("sub-module");
    }

    /// <summary>A finding of a module outside the subscription is refused like the module itself.</summary>
    public Task EnsureModuleAsync(string moduleCode, CancellationToken cancellationToken) =>
        moduleAccess.EnsureEnabledAsync(moduleCode, cancellationToken);

    public Guid OrganizationId => context.RequireOrganizationId();

    public Guid UserId => context.UserId;
}

public sealed class ListFindingsHandler(FindingAccess access, IFindingQueries queries, IClock clock)
{
    public async Task<PagedResult<FindingRowDto>> HandleAsync(string moduleCode, string subModuleCode, FindingListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (module, sub) = await access.EnsureAsync(moduleCode, subModuleCode, cancellationToken);
        var today = IstCalendar.Today(clock);
        var page = await queries.ListAsync(module, sub, query, today, cancellationToken);
        return new PagedResult<FindingRowDto>(page.Items.Select(r => FindingColumns.Shape(r, today)).ToList(), page.Page, page.PageSize, page.TotalCount);
    }
}

/// <summary>
/// Summary cards and charts, always read fresh. Not cached on purpose: a cache factory can run without the request's
/// context, so the tenant filter would see no organisation and cache an empty summary; and scans finish in the
/// Worker, whose cache invalidation does not reach the API. The queries are small and use the organisation indexes.
/// </summary>
public sealed class GetFindingSummaryHandler(FindingAccess access, IFindingQueries queries, IClock clock)
{
    public async Task<FindingSummaryDto> HandleAsync(string moduleCode, string subModuleCode, CancellationToken cancellationToken)
    {
        var (module, sub) = await access.EnsureAsync(moduleCode, subModuleCode, cancellationToken);
        return await queries.SummaryAsync(module, sub, IstCalendar.Today(clock), cancellationToken);
    }
}

/// <summary>Values for the column filter dropdowns of a module table, from the organisation's own results.</summary>
public sealed class GetFilterOptionsHandler(FindingAccess access, IFindingQueries queries, IClock clock)
{
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<CountDto>>> HandleAsync(string moduleCode, string subModuleCode, FilterOptionsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (module, sub) = await access.EnsureAsync(moduleCode, subModuleCode, cancellationToken);
        var keys = (query.Keys ?? []).Where(FindingSearch.IsKey).Distinct(StringComparer.Ordinal).Take(FindingSearch.MaxOptionKeys).ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<CountDto>>(StringComparer.Ordinal);
        }

        return await queries.FilterOptionsAsync(module, sub, keys, IstCalendar.Today(clock), cancellationToken);
    }
}

public sealed class GetFindingHandler(FindingAccess access, IFindingQueries queries, IClock clock)
{
    /// <summary>Another organisation's finding is "not found" (404), never 403 (SEC-AZ-05).</summary>
    public async Task<FindingDetailDto> HandleAsync(Guid findingId, CancellationToken cancellationToken)
    {
        _ = access.OrganizationId;
        var today = IstCalendar.Today(clock);
        var source = await queries.GetAsync(findingId, today, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(source.Row.ModuleCode, cancellationToken);
        return new FindingDetailDto(
            FindingColumns.Shape(source.Row, today),
            source.Row.ModuleCode,
            source.Row.SubModuleCode,
            source.Type,
            source.AutoResolvedAt,
            source.StatusChangedAt,
            source.StatusChangedByName,
            source.Asset,
            source.Whois);
    }
}

public sealed class ListFindingEventsHandler(FindingAccess access, IFindingStore store, IFindingQueries queries)
{
    public async Task<IReadOnlyList<FindingEventDto>> HandleAsync(Guid findingId, CancellationToken cancellationToken)
    {
        _ = access.OrganizationId;
        var finding = await store.FindAsync(findingId, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(finding.ModuleCode, cancellationToken);
        return await queries.EventsAsync(findingId, cancellationToken);
    }
}

/// <summary>Data history of one finding: scans that saw it and changes of its asset (DNS, web, WHOIS …).</summary>
public sealed class GetFindingHistoryHandler(FindingAccess access, IFindingStore store, IFindingQueries queries)
{
    public const int MaxChanges = 200;

    public async Task<FindingHistoryDto> HandleAsync(Guid findingId, CancellationToken cancellationToken)
    {
        _ = access.OrganizationId;
        var finding = await store.FindAsync(findingId, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(finding.ModuleCode, cancellationToken);
        return await queries.HistoryAsync(findingId, MaxChanges, cancellationToken) ?? throw new NotFoundException("finding");
    }
}

/// <summary>
/// Triage (Open / Fixed / Accept Risk / False Positive) with an optional comment. Written to the append-only
/// history with the user as actor; a decision is kept across re-scans (Finding rules).
/// </summary>
public sealed class ChangeFindingStatusHandler(FindingAccess access, IFindingStore store, IAppCache cache, IClock clock)
{
    public async Task HandleAsync(Guid findingId, ChangeFindingStatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = access.OrganizationId;
        var finding = await store.FindAsync(findingId, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(finding.ModuleCode, cancellationToken);

        var userId = access.UserId;
        var now = clock.UtcNow;
        _ = RecordStatus(store, finding, request.Status, userId, now);

        if (!string.IsNullOrWhiteSpace(request.Comment))
        {
            store.Add(FindingEvent.For(finding, FindingEventKind.Comment, userId, null, null, request.Comment));
            store.AddAudit(CommentAudit(finding, userId, now));
        }

        await store.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.OrganizationArea(finding.OrganizationId, "findings"), cancellationToken);
    }

    /// <summary>
    /// Sets the status and, when it really changed, adds the history event and the audit line (saved by the caller).
    /// Shared by the single and the bulk status change so both record exactly the same.
    /// </summary>
    public static bool RecordStatus(IFindingStore store, Finding finding, FindingStatus status, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(finding);
        var before = finding.Status;
        if (!finding.ChangeStatus(status, userId, now))
        {
            return false;
        }

        store.Add(FindingEvent.For(
            finding,
            FindingEventKind.StatusChanged,
            userId,
            FindingColumns.StatusLabel(before),
            FindingColumns.StatusLabel(status),
            null));
        store.AddAudit(AuditEntry.Record(
            now,
            userId,
            finding.OrganizationId,
            "finding.status-changed",
            $"Finding {finding.Reference}: {FindingColumns.StatusLabel(before)} → {FindingColumns.StatusLabel(status)}",
            "finding",
            finding.Id));
        return true;
    }

    /// <summary>Audit line for a comment: who and on which finding, never the comment text.</summary>
    public static AuditEntry CommentAudit(Finding finding, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return AuditEntry.Record(now, userId, finding.OrganizationId, "finding.commented", $"Comment added to finding {finding.Reference}", "finding", finding.Id);
    }
}

public sealed class AddFindingCommentHandler(FindingAccess access, IFindingStore store, IClock clock)
{
    public async Task<FindingEventDto> HandleAsync(Guid findingId, AddFindingCommentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = access.OrganizationId;
        var finding = await store.FindAsync(findingId, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(finding.ModuleCode, cancellationToken);

        var comment = FindingEvent.For(finding, FindingEventKind.Comment, access.UserId, null, null, request.Text);
        store.Add(comment);
        store.AddAudit(ChangeFindingStatusHandler.CommentAudit(finding, access.UserId, clock.UtcNow));
        await store.SaveChangesAsync(cancellationToken);
        return new FindingEventDto(comment.Id, comment.Kind, null, null, null, comment.Text, comment.CreatedAt);
    }
}

public sealed class ListRecentScansHandler(WorkspaceContext context, ModuleAccess moduleAccess, IFindingQueries queries)
{
    public const int MaxScans = 20;

    public async Task<IReadOnlyList<ScanBriefDto>> HandleAsync(string? moduleCode, CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        string? module = null;
        if (!string.IsNullOrWhiteSpace(moduleCode))
        {
            module = (await moduleAccess.EnsureEnabledAsync(moduleCode, cancellationToken)).Code;
        }

        return await queries.RecentScansAsync(module, MaxScans, cancellationToken);
    }
}

/// <summary>A generated file (CSV export).</summary>
public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

/// <summary>
/// CSV export of a module table with the current filters (at most <see cref="MaxRows"/> rows). Cells that a
/// spreadsheet would run as a formula (=, +, -, @, tab, CR) are prefixed with an apostrophe (CSV injection).
/// </summary>
public sealed class ExportFindingsHandler(FindingAccess access, IFindingQueries queries, IClock clock)
{
    public const int MaxRows = 10_000;

    public async Task<ExportFile> HandleAsync(string moduleCode, string subModuleCode, FindingListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (module, sub) = await access.EnsureAsync(moduleCode, subModuleCode, cancellationToken);
        var today = IstCalendar.Today(clock);
        var rows = await queries.ExportAsync(module, sub, query, today, MaxRows, cancellationToken);

        var shaped = rows.Select(r => FindingColumns.Shape(r, today)).ToList();
        List<string> dataKeys = shaped.Count == 0
            ? []
            : shaped[0].Data.Keys.Where(k => k is not "ips" && !k.EndsWith(EvidenceColumns.ToneSuffix, StringComparison.Ordinal)).ToList();

        var csv = new StringBuilder();
        AppendRow(csv, ["Alert ID", .. dataKeys.Select(Header), "Status", "Severity", "First seen", "Last seen"]);
        foreach (var row in shaped)
        {
            AppendRow(csv,
            [
                row.Reference,
                .. dataKeys.Select(k => Format(row.Data.TryGetValue(k, out var v) ? v : null)),
                FindingColumns.StatusLabel(row.Status),
                row.Severity.ToString(),
                FindingColumns.IstDate(row.FirstSeenAt),
                FindingColumns.IstDate(row.LastSeenAt),
            ]);
        }

        var stamp = today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return new ExportFile($"{module}-{sub}-{stamp}.csv", "text/csv; charset=utf-8", bytes);
    }

    /// <summary>CSV cell: quoted, inner quotes doubled, formula starters neutralised.</summary>
    public static string Cell(string? value) => Common.Reports.ReportCsv.Cell(value);

    private static void AppendRow(StringBuilder csv, IEnumerable<string?> cells) =>
        csv.Append(string.Join(',', cells.Select(Cell))).Append("\r\n");

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        IEnumerable<string> list => string.Join(" ", list),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static string Header(string key) => key switch
    {
        "subdomain" => "Subdomain",
        "note" => "Note",
        "ip" => "IP",
        "state" => "State",
        "detected" => "Detected",
        "domain" => "Domain",
        "registrar" => "Registrar",
        "remainingDays" => "Remaining days",
        "expiresAt" => "Expires on",
        "expiryBand" => "Expiry band",
        "privacy" => "WHOIS privacy",
        "asset" => "Asset",
        "parentDomain" => "Parent domain",
        "issuedBy" => "Certificate issued by",
        "location" => "Hosting location",
        "registeredAt" => "Registered on",
        "target" => "Imitates",
        "similarity" => "Similarity %",
        "mx" => "MX record",
        "site" => "Website",
        "registered" => "Registered on",
        "technique" => "Technique",
        "nameservers" => "Name servers",
        "title" => "Page title",
        _ => key,
    };
}
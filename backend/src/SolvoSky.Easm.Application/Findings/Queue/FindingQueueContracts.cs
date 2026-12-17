using System.Text.RegularExpressions;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings.Queue;

// Findings page (SRS 5.6, FR-FND-01…06): one triage queue over every module in the organisation's subscription.
// The module pages keep their own tables (Controllers/Modules/…); this queue only reads the shared finding fields.

/// <summary>Sort orders of the queue. Risk is the default: open first, then most severe, then most recently seen.</summary>
public static class FindingQueueSort
{
    public const string Risk = "risk";
    public const string Newest = "newest";
    public const string Severity = "severity";
    public const string Module = "module";
    public const string LastSeen = "lastSeen";

    public static readonly string[] All = [Risk, Newest, Severity, Module, LastSeen];
}

/// <summary>
/// <c>GET /findings</c> and <c>GET /findings/export</c>. Every filter is optional; <see cref="Assignee"/> is
/// <c>me</c>, <c>none</c> or a user ID; <see cref="Days"/> keeps findings seen in the last 1, 7, 30 or 90 days.
/// </summary>
public sealed class FindingQueueQuery : PagedQuery
{
    public const string AssignedToMe = "me";
    public const string Unassigned = "none";
    public static readonly int[] DayRanges = [1, 7, 30, 90];

    public string? Module { get; init; }

    public string? SubModule { get; init; }

    public FindingSeverity? Severity { get; init; }

    public FindingStatus? Status { get; init; }

    public string? Assignee { get; init; }

    public int? Days { get; init; }

    /// <summary>Export only: CSV or PDF.</summary>
    public ReportFormat Format { get; init; } = ReportFormat.Csv;

    /// <summary>Only these findings (rows ticked on the Findings page, at most <see cref="FindingSelection.MaxIds"/>).</summary>
    public Guid[]? Ids { get; init; }
}

public sealed partial class FindingQueueQueryValidator : PagedQueryValidator<FindingQueueQuery>
{
    public FindingQueueQueryValidator()
    {
        RuleFor(x => x.Module).Matches(CodePattern()).When(x => x.Module is not null).WithMessage("Module must be a module code.");
        RuleFor(x => x.SubModule).Matches(CodePattern()).When(x => x.SubModule is not null).WithMessage("Sub-module must be a sub-module code.");
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Format).IsInEnum();
        RuleFor(x => x.Assignee)
            .Must(a => a is null or FindingQueueQuery.AssignedToMe or FindingQueueQuery.Unassigned || (Guid.TryParse(a, out var id) && id != Guid.Empty))
            .WithMessage("Assignee must be \"me\", \"none\" or a user ID.");
        RuleFor(x => x.Days)
            .Must(d => d is null || FindingQueueQuery.DayRanges.Contains(d.Value))
            .WithMessage("Days must be 1, 7, 30 or 90.");
        RuleFor(x => x.Sort)
            .Must(s => s is null || FindingQueueSort.All.Contains(s, StringComparer.Ordinal))
            .WithMessage("Sort must be risk, newest, severity, module or lastSeen.");
        RuleFor(x => x.Ids).SelectedFindings().When(x => x.Ids is not null);
    }

    [GeneratedRegex("^[a-z0-9-]{1,50}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}

/// <summary>
/// The validated query in database terms: the module/sub-module pairs the user may see (subscription), the
/// resolved assignee and the "seen since" time. Built by the handler, never from raw input.
/// </summary>
public sealed record FindingQueueFilter(
    IReadOnlyCollection<string> AllowedChecks,
    string? Module,
    string? SubModule,
    FindingSeverity? Severity,
    FindingStatus? Status,
    Guid? AssigneeId,
    bool OnlyUnassigned,
    DateTimeOffset? SeenSince,
    string? Search,
    IReadOnlyCollection<string> SearchChecks,
    string Sort,
    IReadOnlyCollection<Guid>? Ids = null)
{
    /// <summary>"module/sub-module", the form of <see cref="AllowedChecks"/> and <see cref="SearchChecks"/>.</summary>
    public static string Check(string moduleCode, string subModuleCode) => $"{moduleCode}/{subModuleCode}";
}

/// <summary>One finding as read for the queue (no evidence: the drawer loads it by ID).</summary>
public sealed record FindingQueueRow(
    Guid Id,
    string Reference,
    string ModuleCode,
    string SubModuleCode,
    string Title,
    string? Note,
    FindingSeverity Severity,
    FindingStatus Status,
    string AssetValue,
    IReadOnlyList<string> Addresses,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    Guid? AssigneeId,
    string? AssigneeName,
    int Comments)
{
    /// <summary>"City, Country" of the asset's first located public address, when known.</summary>
    public string? Location { get; init; }
}

/// <summary>One row of the Findings page. All values are plain text.</summary>
public sealed record FindingQueueItemDto(
    Guid Id,
    string Reference,
    string Title,
    string? Note,
    string ModuleCode,
    string ModuleName,
    string SubModuleCode,
    string SubModuleName,
    FindingSeverity Severity,
    int Risk,
    string Asset,
    string? Location,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    FindingStatus Status,
    Guid? AssigneeId,
    string? AssigneeName,
    int Comments);

/// <summary>Open findings per severity and per module, plus the assignment counters of the cards.</summary>
public sealed record FindingQueueSummaryDto(
    FindingQueueSeverityCounts Open,
    int AssignedToMe,
    int Unassigned,
    IReadOnlyList<FindingQueueModuleDto> Modules);

public sealed record FindingQueueSeverityCounts(int Critical, int High, int Medium, int Low, int Total);

/// <summary>A module of the subscription with its sub-modules (filter dropdowns) and open findings.</summary>
public sealed record FindingQueueModuleDto(string Code, string Name, int Open, IReadOnlyList<FindingQueueSubModuleDto> SubModules);

public sealed record FindingQueueSubModuleDto(string Code, string Name);

/// <summary>Open findings counted per check and severity (database side of the summary).</summary>
public sealed record FindingQueueCountRow(string ModuleCode, string SubModuleCode, FindingSeverity Severity, int Count);

/// <summary>A person a finding can be assigned to: an active Org Admin or Analyst of the organisation.</summary>
public sealed record FindingAssigneeDto(Guid Id, string Name, string Role);

/// <summary><c>PUT /findings/{id}/assignee</c>: a user ID, or null to unassign.</summary>
public sealed record AssignFindingRequest(Guid? AssigneeId);

public sealed class AssignFindingRequestValidator : AbstractValidator<AssignFindingRequest>
{
    public AssignFindingRequestValidator()
    {
        RuleFor(x => x.AssigneeId).Must(id => id != Guid.Empty).WithMessage("Use null to unassign.");
    }
}

/// <summary>Read side of the queue for the current organisation (tenant filter on every finding query).</summary>
public interface IFindingQueueQueries
{
    Task<PagedResult<FindingQueueRow>> ListAsync(FindingQueueFilter filter, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Same filters and order as <see cref="ListAsync"/>, at most <paramref name="max"/> rows.</summary>
    Task<IReadOnlyList<FindingQueueRow>> ExportAsync(FindingQueueFilter filter, int max, CancellationToken cancellationToken);

    Task<IReadOnlyList<FindingQueueCountRow>> CountOpenAsync(IReadOnlyCollection<string> allowedChecks, CancellationToken cancellationToken);

    /// <summary>Open findings of the allowed checks: assigned to <paramref name="userId"/>, and assigned to nobody.</summary>
    Task<(int Mine, int Nobody)> CountAssignmentsAsync(IReadOnlyCollection<string> allowedChecks, Guid userId, CancellationToken cancellationToken);

    /// <summary>Active Org Admins and Analysts of the organisation, by name.</summary>
    Task<IReadOnlyList<FindingAssigneeDto>> ListAssigneesAsync(Guid organizationId, CancellationToken cancellationToken);
}
using System.Text.Json;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.Findings;

// Findings API (AssetScope plan, "Customer workspace"). Shared by every module: each sub-module has its own
// controller (Api/Controllers/Modules/…) and column shaping (Application/Modules/…), and uses these contracts.

/// <summary>Renewal window of a domain (WHOIS WatchGuard): Critical &lt; 30 days (or expired), Warning &lt; 60 days.</summary>
public enum ExpiryBand
{
    Critical,
    Warning,
    Healthy,
    Unknown,
}

public sealed class FindingListQuery : PagedQuery
{
    /// <summary>Column keys of the module tables (catalog.column_definitions) that the API can sort on.</summary>
    public static readonly string[] SortFields =
        ["id", "detected", "lastSeen", "severity", "status", "subdomain", "domain", "asset", "state", "registrar", "remainingDays", "privacy",
         "expiresAt", "registeredAt", "issuedBy"];

    public FindingStatus? Status { get; init; }

    public FindingSeverity? Severity { get; init; }

    /// <summary>Subdomain Mapper: New / Active / Inactive.</summary>
    public AssetState? State { get; init; }

    /// <summary>WHOIS WatchGuard: renewal window.</summary>
    public ExpiryBand? ExpiryBand { get; init; }

    /// <summary>Column filters as "key:value" (e.g. "service:SSH"); rows must show that value in that column.</summary>
    public string[]? Filter { get; init; }

    /// <summary>Only these findings (rows ticked in the table, at most <see cref="FindingSelection.MaxIds"/>).</summary>
    public Guid[]? Ids { get; init; }
}

public sealed class FindingListQueryValidator : PagedQueryValidator<FindingListQuery>
{
    public FindingListQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.State).IsInEnum();
        RuleFor(x => x.ExpiryBand).IsInEnum();
        RuleFor(x => x.Filter)
            .Must(f => f is null || f.Length <= FindingSearch.MaxFilters)
            .WithMessage($"At most {FindingSearch.MaxFilters} column filters.");
        RuleForEach(x => x.Filter)
            .Must(f => FindingSearch.TryParse(f, out _))
            .WithMessage("A column filter is \"column:value\" with a known column name and up to 200 characters of text.");
        RuleFor(x => x.Ids).SelectedFindings().When(x => x.Ids is not null);
    }
}

/// <summary>Columns whose values the filter dropdowns of a module table list.</summary>
public sealed class FilterOptionsQuery
{
    public string[]? Keys { get; init; }
}

public sealed class FilterOptionsQueryValidator : AbstractValidator<FilterOptionsQuery>
{
    public FilterOptionsQueryValidator()
    {
        RuleFor(x => x.Keys)
            .Must(k => k is null || k.Length <= FindingSearch.MaxOptionKeys)
            .WithMessage($"At most {FindingSearch.MaxOptionKeys} columns.");
        RuleForEach(x => x.Keys).Must(FindingSearch.IsKey).WithMessage("Unknown column.");
    }
}

/// <summary>Everything the module tables, the export and the summary need about one finding (no tenant data of others).</summary>
public sealed record FindingRawRow(
    Guid FindingId,
    string Reference,
    string ModuleCode,
    string SubModuleCode,
    FindingSeverity Severity,
    FindingStatus Status,
    string Title,
    string? Note,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    int Comments,
    string AssetValue,
    AssetState AssetState,
    IReadOnlyList<string> Addresses,
    string? Registrar,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? ExpiresAt,
    bool? PrivacyEnabled)
{
    /// <summary>The verified domain the asset was found under (Subdomain Mapper: "parent domain").</summary>
    public string? RootDomain { get; init; }

    /// <summary>Issuer of the TLS certificate the host presents.</summary>
    public string? TlsIssuer { get; init; }

    /// <summary>Hosting location ("City, Country") of the domain's own address (WHOIS WatchGuard).</summary>
    public string? Location { get; init; }

    /// <summary>Country (ISO 3166 alpha-2 code and name) of the first address in the evidence, from the stored IP locations (Domain Impersonation rows scanned before their country was known).</summary>
    public string? CountryCode { get; init; }

    /// <summary>Name of <see cref="CountryCode"/>, for the flag's tooltip.</summary>
    public string? CountryName { get; init; }

    /// <summary>Evidence JSON of the last scan (Email Security: column values and detail cards).</summary>
    public string? Evidence { get; init; }
}

/// <summary>
/// One table row. <see cref="Data"/> holds the sub-module's column values keyed by column key (strings, numbers
/// or string lists), exactly as the module table shows them; all values are plain text.
/// </summary>
public sealed record FindingRowDto(
    Guid FindingId,
    string Reference,
    FindingSeverity Severity,
    FindingStatus Status,
    string Title,
    string? Note,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    int Comments,
    IReadOnlyDictionary<string, object?> Data);

public sealed record CountDto(string Name, long Value);

/// <summary>Last scan of the module, for "Last scanned" on the page (no names or internal details).</summary>
public sealed record ScanBriefDto(
    Guid Id,
    string ModuleCode,
    string? SubModuleCode,
    ScanTrigger Trigger,
    ScanStatus Status,
    int ProgressPercent,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

/// <summary>
/// Summary cards and charts. <see cref="Groups"/> counts findings per value of a row field, keyed like the table
/// columns: always "status", "severity" and "detected" (per day, last 30 days); per sub-module e.g. "state",
/// "expiryBand", "privacy", "registrar".
/// </summary>
public sealed record FindingSummaryDto(long Total, IReadOnlyDictionary<string, IReadOnlyList<CountDto>> Groups, ScanBriefDto? LastScan);

public sealed record AssetEvidenceDto(
    AssetKind Kind,
    string Value,
    string RootDomain,
    AssetState State,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset LastCheckedAt,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> Addresses,
    IReadOnlyList<string> CnameChain,
    bool IsWildcard,
    bool DanglingCname,
    bool HasNonPublicAddress,
    int? HttpStatus,
    int? HttpsStatus,
    bool? HttpsRedirect,
    string? HttpTitle,
    string? HttpServer,
    string? ProbeError,
    DateTimeOffset? ProbedAt);

public sealed record WhoisEvidenceDto(
    string Domain,
    WhoisSource Source,
    string Server,
    string? Registrar,
    string? RegistrarIanaId,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? RegistryUpdatedAt,
    DateTimeOffset? ExpiresAt,
    int? RemainingDays,
    ExpiryBand ExpiryBand,
    IReadOnlyList<string> StatusCodes,
    IReadOnlyList<string> NameServers,
    bool? PrivacyEnabled,
    bool? DnssecSigned,
    bool HasTransferLock,
    DateTimeOffset FetchedAt,
    string? PreviousRegistrar,
    IReadOnlyList<string> PreviousNameServers,
    DateTimeOffset? RegistrarChangedAt,
    DateTimeOffset? NameServersChangedAt);

/// <summary>View dialog: the row plus the evidence it is based on (DNS records, HTTP probe or WHOIS record).</summary>
public sealed record FindingDetailDto(
    FindingRowDto Row,
    string ModuleCode,
    string SubModuleCode,
    string Type,
    DateTimeOffset? AutoResolvedAt,
    DateTimeOffset? StatusChangedAt,
    string? StatusChangedByName,
    AssetEvidenceDto Asset,
    WhoisEvidenceDto? Whois);

/// <summary>Detail as read from the database, before the row is shaped.</summary>
public sealed record FindingDetailSource(
    FindingRawRow Row,
    string Type,
    DateTimeOffset? AutoResolvedAt,
    DateTimeOffset? StatusChangedAt,
    string? StatusChangedByName,
    AssetEvidenceDto Asset,
    WhoisEvidenceDto? Whois);

/// <summary>One change of the finding's asset, as observed by a scan (values of that scan, module-shaped JSON).</summary>
public sealed record AssetChangeDto(Guid Id, string Kind, JsonElement Data, Guid? ScanId, DateTimeOffset ObservedAt);

/// <summary>
/// Data history of a finding: its key and latest evidence, how many scans saw it (within the retention period) and
/// the change history of its asset, newest first.
/// </summary>
public sealed record FindingHistoryDto(
    string Key,
    JsonElement? Evidence,
    int SeenInScans,
    DateTimeOffset? FirstScanSeenAt,
    IReadOnlyList<AssetChangeDto> Changes);

/// <summary>History entry. <see cref="ActorName"/> is null for changes made by the scanner.</summary>
public sealed record FindingEventDto(Guid Id, FindingEventKind Kind, string? ActorName, string? From, string? To, string? Text, DateTimeOffset At);

public sealed record ChangeFindingStatusRequest(FindingStatus Status, string? Comment);

public sealed record AddFindingCommentRequest(string Text);

public sealed class ChangeFindingStatusRequestValidator : AbstractValidator<ChangeFindingStatusRequest>
{
    public ChangeFindingStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Comment).CommentText();
    }
}

public sealed class AddFindingCommentRequestValidator : AbstractValidator<AddFindingCommentRequest>
{
    public AddFindingCommentRequestValidator()
    {
        RuleFor(x => x.Text).NotEmpty().CommentText();
    }
}

internal static class CommentRules
{
    /// <summary>Multi-line plain text: at most 2,000 characters, no control characters except line breaks and tabs.</summary>
    public static IRuleBuilderOptions<T, string?> CommentText<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder
            .Must(value => value is null || (value.Trim().Length <= FindingEvent.TextMaxLength && !value.Any(c => char.IsControl(c) && c is not '\n' and not '\r' and not '\t')))
            .WithMessage($"Must be at most {FindingEvent.TextMaxLength} characters and must not contain control characters.");
}

/// <summary>Read side of findings for the current organisation (tenant filter applies to every query).</summary>
public interface IFindingQueries
{
    Task<PagedResult<FindingRawRow>> ListAsync(string moduleCode, string subModuleCode, FindingListQuery query, DateOnly today, CancellationToken cancellationToken);

    /// <summary>Same filters and order as <see cref="ListAsync"/>, without paging, at most <paramref name="max"/> rows.</summary>
    Task<IReadOnlyList<FindingRawRow>> ExportAsync(string moduleCode, string subModuleCode, FindingListQuery query, DateOnly today, int max, CancellationToken cancellationToken);

    Task<FindingSummaryDto> SummaryAsync(string moduleCode, string subModuleCode, DateOnly today, CancellationToken cancellationToken);

    /// <summary>Values shown in each of the <paramref name="keys"/> columns, with how many rows show them (filter dropdowns).</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<CountDto>>> FilterOptionsAsync(string moduleCode, string subModuleCode, IReadOnlyCollection<string> keys, DateOnly today, CancellationToken cancellationToken);

    Task<FindingDetailSource?> GetAsync(Guid findingId, DateOnly today, CancellationToken cancellationToken);

    Task<IReadOnlyList<FindingEventDto>> EventsAsync(Guid findingId, CancellationToken cancellationToken);

    /// <summary>Data history of a finding (null when not found in the current organisation).</summary>
    Task<FindingHistoryDto?> HistoryAsync(Guid findingId, int maxChanges, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScanBriefDto>> RecentScansAsync(string? moduleCode, int take, CancellationToken cancellationToken);
}

/// <summary>Write side: triage and comments (tracked entities of the current organisation).</summary>
public interface IFindingStore
{
    Task<Finding?> FindAsync(Guid findingId, CancellationToken cancellationToken);

    /// <summary>Tracked findings of the current organisation with these IDs (others are simply not returned).</summary>
    Task<IReadOnlyList<Finding>> FindManyAsync(IReadOnlyCollection<Guid> findingIds, CancellationToken cancellationToken);

    void Add(FindingEvent findingEvent);

    /// <summary>Audit-log entry saved with the change (e.g. an assignment).</summary>
    void AddAudit(Domain.Audit.AuditEntry entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
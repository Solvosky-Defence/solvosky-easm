using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Reports;

namespace SolvoSky.Easm.Application.Workspace;

// Users → Activity: the organisation's audit log (SRS FR-SET / SEC-LOG) as Org Admins see it. It shows what the
// organisation's own people did (findings, identifiers, takedowns, downloads, sign-ins, pages opened) and every change
// to its users. Actions of SolvoSky staff on other things (plan, billing, scanning set-up) stay internal.

/// <summary>
/// One line of the activity log. <see cref="Category"/> is the part of the action before the dot (user, finding,
/// page …); <see cref="ActorRole"/> is "Org Admin", "Analyst", "SolvoSky support" or "System".
/// </summary>
public sealed record TeamActivityDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Action,
    string Category,
    string Summary,
    Guid? ActorId,
    string ActorName,
    string ActorRole,
    string? TargetType,
    string? IpAddress);

/// <summary>A person of the organisation for the Actor filter.</summary>
public sealed record ActivityActorDto(Guid Id, string Name, string Role);

/// <summary>Filter values for the Activity tab: people, action categories and resource types.</summary>
public sealed record TeamActivityOptionsDto(IReadOnlyList<ActivityActorDto> Actors, IReadOnlyList<string> Categories, IReadOnlyList<string> Resources);

public static class TeamActivityVocabulary
{
    /// <summary>Audit Log → Admin Activity: Org Admins, SolvoSky support and the system.</summary>
    public const string AdminScope = "admins";

    /// <summary>Audit Log → User Activity: Analysts.</summary>
    public const string UserScope = "users";

    public const int MaxActors = 20;
    public const int MaxRangeDays = 366;

    /// <summary>Action categories (the part before the dot) shown in the log.</summary>
    public static readonly string[] Categories = ["auth", "user", "finding", "identifier", "takedown", "report", "page", "ui"];

    /// <summary>Resource (target) types shown in the log.</summary>
    public static readonly string[] Resources = ["user", "finding", "identifier", "takedown", "report", "page"];

    public static string CategoryOf(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var dot = action.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 ? action[..dot] : action;
    }
}

/// <summary>
/// <c>GET /team/activity</c> and its export. <see cref="Actor"/> holds user IDs (repeat the parameter for several);
/// <see cref="From"/> and <see cref="To"/> are India dates, both included.
/// </summary>
public sealed class TeamActivityQuery : PagedQuery
{
    /// <summary><c>admins</c> (Org Admins, SolvoSky support, system) or <c>users</c> (Analysts); none = everyone.</summary>
    public string? Scope { get; init; }

    public Guid[]? Actor { get; init; }

    public string? Category { get; init; }

    public string? Resource { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>Export only: CSV or PDF.</summary>
    public ReportFormat Format { get; init; } = ReportFormat.Csv;
}

public sealed class TeamActivityQueryValidator : PagedQueryValidator<TeamActivityQuery>
{
    public TeamActivityQueryValidator()
    {
        RuleFor(x => x.Actor)
            .Must(a => a is null || (a.Length <= TeamActivityVocabulary.MaxActors && a.All(id => id != Guid.Empty)))
            .WithMessage($"Choose at most {TeamActivityVocabulary.MaxActors} people.");
        RuleFor(x => x.Scope)
            .Must(s => s is null or TeamActivityVocabulary.AdminScope or TeamActivityVocabulary.UserScope)
            .WithMessage("Scope must be admins or users.");
        RuleFor(x => x.Category)
            .Must(c => c is null || TeamActivityVocabulary.Categories.Contains(c, StringComparer.Ordinal))
            .WithMessage("Unknown action type.");
        RuleFor(x => x.Resource)
            .Must(r => r is null || TeamActivityVocabulary.Resources.Contains(r, StringComparer.Ordinal))
            .WithMessage("Unknown resource type.");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null)
            .WithMessage("The end date must be on or after the start date.");
        RuleFor(x => x)
            .Must(x => x.From is null || x.To is null || x.To.Value.DayNumber - x.From.Value.DayNumber < TeamActivityVocabulary.MaxRangeDays)
            .WithMessage($"Choose at most {TeamActivityVocabulary.MaxRangeDays} days.")
            .WithName("To");
        RuleFor(x => x.Sort).Null().WithMessage("The activity log is always newest first.");
        RuleFor(x => x.Format).IsInEnum();
    }
}

/// <summary>The validated query in database terms (UTC bounds, end exclusive). Built by <see cref="TeamActivityFilters"/>.</summary>
public sealed record TeamActivityFilter(
    string? Scope,
    IReadOnlyCollection<Guid> Actors,
    string? Category,
    string? Resource,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtcExclusive,
    string? Search);

public static class TeamActivityFilters
{
    public static TeamActivityFilter Build(TeamActivityQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return new TeamActivityFilter(
            query.Scope,
            (query.Actor ?? []).Distinct().ToList(),
            query.Category,
            query.Resource,
            query.From is { } from ? IstMidnight(from) : null,
            query.To is { } to ? IstMidnight(to.AddDays(1)) : null,
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim());
    }

    /// <summary>Start of an India day, in UTC (PostgreSQL timestamptz parameters must be UTC).</summary>
    public static DateTimeOffset IstMidnight(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), IstCalendar.Offset).ToUniversalTime();
}

public sealed class ListTeamActivityHandler(WorkspaceContext context, ITeamInsightQueries queries)
{
    public Task<PagedResult<TeamActivityDto>> HandleAsync(TeamActivityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return queries.ActivityAsync(context.RequireOrganizationId(), TeamActivityFilters.Build(query), query.ToPageRequest(), cancellationToken);
    }
}

public sealed class GetTeamActivityOptionsHandler(WorkspaceContext context, ITeamInsightQueries queries)
{
    public async Task<TeamActivityOptionsDto> HandleAsync(CancellationToken cancellationToken)
    {
        var actors = await queries.ListActorsAsync(context.RequireOrganizationId(), cancellationToken);
        return new TeamActivityOptionsDto(actors, TeamActivityVocabulary.Categories, TeamActivityVocabulary.Resources);
    }
}

/// <summary>CSV or PDF of the activity log with the current filters (formula-injection safe, at most 10,000 rows).</summary>
public sealed class ExportTeamActivityHandler(WorkspaceContext context, ITeamInsightQueries queries, ReportExporter exporter)
{
    public static readonly string[] Headers = ["Time (IST)", "Actor", "Role", "Action", "Resource", "Details", "IP address"];

    public async Task<Findings.ExportFile> HandleAsync(TeamActivityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var organizationId = context.RequireOrganizationId();
        var rows = await queries.ExportActivityAsync(organizationId, TeamActivityFilters.Build(query), ReportExporter.MaxRows, cancellationToken);
        var title = query.Scope switch
        {
            TeamActivityVocabulary.AdminScope => "Admin activity",
            TeamActivityVocabulary.UserScope => "User activity",
            _ => "Activity log",
        };
        var table = new ReportTable(
            title,
            [ReportText.Rows(rows.Count) + (rows.Count >= ReportExporter.MaxRows ? " (limit reached – narrow the filters)" : string.Empty)],
            Headers,
            rows.Select(Cells).ToList());
        return exporter.Create(table, query.Format, query.Scope is null ? "activity" : $"activity-{query.Scope}");
    }

    public static IReadOnlyList<string> Cells(TeamActivityDto row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return
        [
            ReportText.IstDateTime(row.OccurredAt),
            row.ActorName,
            row.ActorRole,
            row.Action,
            row.TargetType ?? string.Empty,
            row.Summary,
            row.IpAddress ?? string.Empty,
        ];
    }
}
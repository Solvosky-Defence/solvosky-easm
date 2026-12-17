using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>One activity line as read from the audit log or the page views (query shape only, member-init).</summary>
internal sealed class ActivityRow
{
    public Guid Id { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public string Action { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public Guid? ActorId { get; init; }

    public string? TargetType { get; init; }

    public string? IpAddress { get; init; }
}

/// <summary>
/// Users page counters and the organisation's activity log. Users, audit entries and page views are filtered on the
/// organisation explicitly. The log holds what the organisation's own people did plus every change to its users;
/// other actions of SolvoSky staff (plan, billing, scanning set-up) are not shown to customers.
/// </summary>
internal sealed class TeamInsightQueries(EasmDbContext db) : ITeamInsightQueries
{
    public const string SupportName = "SolvoSky support";
    public const string SystemName = "System";
    private const string UserTarget = "user";
    private const string ScreenPages = "page";
    private const string ScreenClicks = "ui";

    public async Task<TeamSummaryDto> SummaryAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var groups = await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId)
            .GroupBy(u => new { u.Role, u.Status })
            .Select(g => new { g.Key.Role, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int Tally(Func<UserRole, UserStatus, bool> match) => groups.Where(g => match(g.Role, g.Status)).Sum(g => g.Count);
        return new TeamSummaryDto(
            Tally((_, _) => true),
            Tally((role, _) => role == UserRole.OrgAdmin),
            Tally((role, _) => role == UserRole.Analyst),
            Tally((_, status) => status is UserStatus.PendingInvitation or UserStatus.SetupPending),
            Tally((_, status) => status == UserStatus.Active),
            Tally((_, status) => status == UserStatus.Disabled));
    }

    public async Task<PagedResult<TeamActivityDto>> ActivityAsync(Guid organizationId, TeamActivityFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);
        var source = await FilteredAsync(organizationId, filter, cancellationToken).ConfigureAwait(false);
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        if (total <= page.Skip)
        {
            return new PagedResult<TeamActivityDto>([], page.Page, page.PageSize, total);
        }

        var rows = await Newest(source).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<TeamActivityDto>(await ShapeAsync(organizationId, rows, cancellationToken).ConfigureAwait(false), page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<TeamActivityDto>> ExportActivityAsync(Guid organizationId, TeamActivityFilter filter, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var source = await FilteredAsync(organizationId, filter, cancellationToken).ConfigureAwait(false);
        var rows = await Newest(source).Take(Math.Clamp(max, 1, 10_000)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ShapeAsync(organizationId, rows, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ActivityActorDto>> ListActorsAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var people = await Members(organizationId).ToListAsync(cancellationToken).ConfigureAwait(false);
        return people.Select(p => new ActivityActorDto(p.Id, p.DisplayName, RoleName(p.Role))).ToList();
    }

    private IQueryable<User> Members(Guid organizationId) =>
        db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId)
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Id)
            .Take(500);

    /// <summary>Audit rows and page views of the organisation with every filter applied, as one query (UNION ALL).</summary>
    private async Task<IQueryable<ActivityRow>> FilteredAsync(Guid organizationId, TeamActivityFilter filter, CancellationToken cancellationToken)
    {
        var members = db.Users.Where(u => u.OrganizationId == organizationId).Select(u => u.Id);

        // Search also finds people by name: their IDs join the actor match.
        List<Guid> named = [];
        string? pattern = null;
        if (filter.Search is { } search)
        {
            pattern = Like.Contains(search);
            named = await db.Users.AsNoTracking()
                .Where(u => u.OrganizationId == organizationId && EF.Functions.ILike(u.DisplayName, pattern, Like.EscapeCharacter))
                .Select(u => u.Id)
                .Take(100)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        var audit = db.AuditEntries.AsNoTracking()
            .Where(a => a.OrganizationId == organizationId
                && (a.TargetType == UserTarget || (a.ActorUserId != null && members.Contains(a.ActorUserId.Value))));
        var views = db.UiEvents.AsNoTracking().Where(e => e.OrganizationId == organizationId);

        // Admin Activity: Org Admins, SolvoSky support and the system. User Activity: Analysts.
        var analysts = db.Users.Where(u => u.OrganizationId == organizationId && u.Role == UserRole.Analyst).Select(u => u.Id);
        if (filter.Scope == TeamActivityVocabulary.UserScope)
        {
            audit = audit.Where(a => a.ActorUserId != null && analysts.Contains(a.ActorUserId.Value));
            views = views.Where(e => analysts.Contains(e.UserId));
        }
        else if (filter.Scope == TeamActivityVocabulary.AdminScope)
        {
            audit = audit.Where(a => a.ActorUserId == null || !analysts.Contains(a.ActorUserId.Value));
            views = views.Where(e => !analysts.Contains(e.UserId));
        }

        var actors = filter.Actors.ToList();
        if (actors.Count > 0)
        {
            audit = audit.Where(a => a.ActorUserId != null && actors.Contains(a.ActorUserId.Value));
            views = views.Where(e => actors.Contains(e.UserId));
        }

        if (filter.FromUtc is { } from)
        {
            audit = audit.Where(a => a.OccurredAt >= from);
            views = views.Where(e => e.OccurredAt >= from);
        }

        if (filter.ToUtcExclusive is { } to)
        {
            audit = audit.Where(a => a.OccurredAt < to);
            views = views.Where(e => e.OccurredAt < to);
        }

        if (pattern is not null)
        {
            audit = audit.Where(a => EF.Functions.ILike(a.Summary, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(a.Action, pattern, Like.EscapeCharacter)
                || (a.ActorUserId != null && named.Contains(a.ActorUserId.Value)));
            views = views.Where(e => EF.Functions.ILike(e.Title, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(e.Path, pattern, Like.EscapeCharacter)
                || (e.Label != null && EF.Functions.ILike(e.Label, pattern, Like.EscapeCharacter))
                || named.Contains(e.UserId));
        }

        // Screen activity: "page" = pages opened, "ui" = clicks; both are about a page (resource "page").
        var includeViews = (filter.Category is null or ScreenPages or ScreenClicks) && (filter.Resource is null or ScreenPages);
        var includeAudit = filter.Category is not (ScreenPages or ScreenClicks) && filter.Resource is not ScreenPages;
        if (filter.Category == ScreenPages)
        {
            views = views.Where(e => e.Kind == UiEventKind.PageView);
        }
        else if (filter.Category == ScreenClicks)
        {
            views = views.Where(e => e.Kind == UiEventKind.Click);
        }

        if (includeAudit && filter.Category is { } category)
        {
            // The category comes from a fixed list (validated), so it holds no LIKE wildcards.
            var prefix = category + ".%";
            audit = audit.Where(a => EF.Functions.Like(a.Action, prefix));
        }

        if (filter.Resource is { } resource && resource != ScreenPages)
        {
            audit = audit.Where(a => a.TargetType == resource);
        }

        var auditRows = audit.Select(a => new ActivityRow
        {
            Id = a.Id,
            OccurredAt = a.OccurredAt,
            Action = a.Action,
            Summary = a.Summary,
            ActorId = a.ActorUserId,
            TargetType = a.TargetType,
            IpAddress = a.IpAddress,
        });
        var viewRows = views.Select(e => new ActivityRow
        {
            Id = e.Id,
            OccurredAt = e.OccurredAt,
            Action = e.Kind == UiEventKind.Click ? ActivityActions.Clicked : ActivityActions.PageViewed,
            Summary = e.Kind == UiEventKind.Click
                ? "Clicked “" + e.Label + "” on " + e.Title + " · " + e.Path
                : e.Title + " · " + e.Path,
            ActorId = e.UserId,
            TargetType = ScreenPages,
            IpAddress = e.IpAddress,
        });

        return (includeAudit, includeViews) switch
        {
            (true, true) => auditRows.Concat(viewRows),
            (true, false) => auditRows,
            (false, true) => viewRows,
            _ => auditRows.Where(_ => false),
        };
    }

    private static IQueryable<ActivityRow> Newest(IQueryable<ActivityRow> source) =>
        source.OrderByDescending(r => r.OccurredAt).ThenByDescending(r => r.Id);

    /// <summary>Names and roles of the actors: the organisation's own people by name, anyone else as SolvoSky support.</summary>
    private async Task<List<TeamActivityDto>> ShapeAsync(Guid organizationId, List<ActivityRow> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.ActorId).OfType<Guid>().Distinct().ToList();
        var people = await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId && ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.Role })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var byId = people.ToDictionary(p => p.Id);

        return rows.Select(r =>
        {
            var (name, role) = r.ActorId is not { } id
                ? (SystemName, SystemName)
                : byId.TryGetValue(id, out var person)
                    ? (person.DisplayName, RoleName(person.Role))
                    : (SupportName, SupportName);
            return new TeamActivityDto(
                r.Id,
                r.OccurredAt,
                r.Action,
                TeamActivityVocabulary.CategoryOf(r.Action),
                r.Summary,
                byId.ContainsKey(r.ActorId ?? Guid.Empty) ? r.ActorId : null,
                name,
                role,
                r.TargetType,
                r.IpAddress);
        }).ToList();
    }

    private static string RoleName(UserRole role) => role switch
    {
        UserRole.OrgAdmin => "Org Admin",
        UserRole.Analyst => "Analyst",
        _ => SupportName,
    };
}
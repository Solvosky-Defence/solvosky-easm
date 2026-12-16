using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>
/// Users page counters and activity. Users and audit entries are not tenant-filtered, so every query filters on
/// the organisation explicitly. Activity shows only changes to users (target type "user") of that organisation.
/// </summary>
internal sealed class TeamInsightQueries(EasmDbContext db) : ITeamInsightQueries
{
    public const string SupportName = "SolvoSky support";
    private const string UserTarget = "user";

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

    public async Task<PagedResult<TeamActivityDto>> ActivityAsync(Guid organizationId, TeamActivityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = db.AuditEntries.AsNoTracking()
            .Where(a => a.OrganizationId == organizationId && a.TargetType == UserTarget);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(a => EF.Functions.ILike(a.Summary, pattern, Like.EscapeCharacter));
        }

        var page = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        if (total <= page.Skip)
        {
            return new PagedResult<TeamActivityDto>([], page.Page, page.PageSize, total);
        }

        var items = await source
            .OrderByDescending(a => a.OccurredAt)
            .ThenByDescending(a => a.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(a => new
            {
                a.Id,
                a.OccurredAt,
                a.Action,
                a.Summary,
                a.ActorUserId,

                // Only names of the organisation's own people are shown; SolvoSky staff stay anonymous.
                Member = db.Users
                    .Where(u => u.Id == a.ActorUserId && u.OrganizationId == organizationId)
                    .Select(u => u.DisplayName)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<TeamActivityDto>(
            items.Select(a => new TeamActivityDto(a.Id, a.OccurredAt, a.Action, a.Summary, a.Member ?? (a.ActorUserId is null ? "System" : SupportName))).ToList(),
            page.Page,
            page.PageSize,
            total);
    }
}
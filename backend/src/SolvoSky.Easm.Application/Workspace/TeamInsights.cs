using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Application.Workspace;

// Users page (Members and Activity tabs) for Org Admins. The organisation always comes from the token.

/// <summary>Counter cards of the Members tab. Pending = invited, not signed in and set up yet.</summary>
public sealed record TeamSummaryDto(int Total, int OrgAdmins, int Analysts, int Pending, int Active, int Suspended);

/// <summary>
/// One line of the Activity tab: a change to a user of the organisation (invited, renamed, invitation resent,
/// suspended, reactivated). People outside the organisation are shown as "SolvoSky support".
/// </summary>
public sealed record TeamActivityDto(Guid Id, DateTimeOffset OccurredAt, string Action, string Summary, string ActorName);

public sealed class TeamActivityQuery : PagedQuery
{
}

public sealed class TeamActivityQueryValidator : PagedQueryValidator<TeamActivityQuery>
{
}

/// <summary>Read side of the Users page counters and activity (always one organisation).</summary>
public interface ITeamInsightQueries
{
    Task<TeamSummaryDto> SummaryAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<PagedResult<TeamActivityDto>> ActivityAsync(Guid organizationId, TeamActivityQuery query, CancellationToken cancellationToken);
}

public sealed class GetTeamSummaryHandler(WorkspaceContext context, ITeamInsightQueries queries)
{
    public Task<TeamSummaryDto> HandleAsync(CancellationToken cancellationToken) =>
        queries.SummaryAsync(context.RequireOrganizationId(), cancellationToken);
}

public sealed class ListTeamActivityHandler(WorkspaceContext context, ITeamInsightQueries queries)
{
    public Task<PagedResult<TeamActivityDto>> HandleAsync(TeamActivityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return queries.ActivityAsync(context.RequireOrganizationId(), query, cancellationToken);
    }
}
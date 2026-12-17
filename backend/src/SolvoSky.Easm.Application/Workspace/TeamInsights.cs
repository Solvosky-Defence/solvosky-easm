using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Application.Workspace;

// Users page (Members and Activity tabs) for Org Admins. The organisation always comes from the token.

/// <summary>Counter cards of the Members tab. Pending = invited, not signed in and set up yet.</summary>
public sealed record TeamSummaryDto(int Total, int OrgAdmins, int Analysts, int Pending, int Active, int Suspended);

/// <summary>Read side of the Users page counters and the activity log (always one organisation).</summary>
public interface ITeamInsightQueries
{
    Task<TeamSummaryDto> SummaryAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<PagedResult<TeamActivityDto>> ActivityAsync(Guid organizationId, TeamActivityFilter filter, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Same filters and order as <see cref="ActivityAsync"/>, at most <paramref name="max"/> rows.</summary>
    Task<IReadOnlyList<TeamActivityDto>> ExportActivityAsync(Guid organizationId, TeamActivityFilter filter, int max, CancellationToken cancellationToken);

    /// <summary>Everyone of the organisation (any status), for the Actor filter.</summary>
    Task<IReadOnlyList<ActivityActorDto>> ListActorsAsync(Guid organizationId, CancellationToken cancellationToken);
}

public sealed class GetTeamSummaryHandler(WorkspaceContext context, ITeamInsightQueries queries)
{
    public Task<TeamSummaryDto> HandleAsync(CancellationToken cancellationToken) =>
        queries.SummaryAsync(context.RequireOrganizationId(), cancellationToken);
}
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.UnitTests.WatchList;

/// <summary>Workspace with exactly one AssetScope identifier (any other id is not found, like another tenant's).</summary>
internal sealed class OneWatchListItem(WatchListItemDto item) : IWorkspaceQueries
{
    public Task<MeUserRow?> GetUserAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult<MeUserRow?>(null);

    public Task<MeOrganizationDto?> GetOrganizationAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken) =>
        Task.FromResult<MeOrganizationDto?>(null);

    public Task<IReadOnlyList<string>?> GetEnabledModulesAsync(Guid organizationId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>?>(null);

    public Task<PagedResult<WatchListItemDto>> ListWatchListAsync(WatchListQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedResult<WatchListItemDto>([item], 1, 25, 1));

    public Task<WatchListItemDto?> GetWatchListItemAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(id == item.Id ? item : null);
}
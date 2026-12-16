using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.UnitTests.WatchList;

/// <summary>In-memory Watch List of ONE organisation (the tenant filter is the database's job, tested in integration).</summary>
internal sealed class FakeWatchListQueries : IWatchListQueries
{
    public List<WatchListTarget> Targets { get; } = [];

    public List<WatchListHostRow> Hosts { get; } = [];

    public Dictionary<string, WatchListLocation> Locations { get; } = new(StringComparer.Ordinal);

    public List<WatchListItemDto> Identifiers { get; } = [];

    public List<WatchListAlertRow> Alerts { get; } = [];

    public Task<IReadOnlyList<WatchListAlertRow>> ListOpenAlertsAsync(IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WatchListAlertRow>>(Alerts);

    public List<WatchListAlertRow> ClosedAlerts { get; } = [];

    /// <summary>The "since" of the last closed-alerts query, to check it is sent in UTC.</summary>
    public DateTimeOffset? ClosedSince { get; private set; }

    public Task<IReadOnlyList<WatchListAlertRow>> ListClosedAlertsAsync(IReadOnlyList<WatchListTarget> targets, DateTimeOffset since, CancellationToken cancellationToken)
    {
        ClosedSince = since;
        return Task.FromResult<IReadOnlyList<WatchListAlertRow>>(ClosedAlerts.Where(a => a.ClosedAt >= since).ToList());
    }

    public Task<WatchListTarget?> GetTargetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Targets.FirstOrDefault(t => t.Id == id));

    public Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken) =>
        Task.FromResult<string?>("Bank of Test");

    public Task<IReadOnlyList<WatchListTarget>> ListTargetsAsync(int max, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WatchListTarget>>(Targets.Take(max).ToList());

    public Task<IReadOnlyList<WatchListHostRow>> ListHostsAsync(IReadOnlyCollection<string> roots, bool includeInactive, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WatchListHostRow>>(Hosts
            .Where(h => roots.Contains(h.RootDomain) && (includeInactive || WatchListFootprint.IsLive(h.State)))
            .ToList());

    public Task<IReadOnlyList<WatchListHostRow>> ListHostsOnAddressAsync(string ip, int max, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WatchListHostRow>>(Hosts.Where(h => h.Addresses.Contains(ip)).Take(max).ToList());

    public Task<PagedResult<WatchListSubdomainDto>> ListSubdomainsAsync(string root, WatchListSubdomainQuery query, CancellationToken cancellationToken)
    {
        var items = Hosts.Where(h => h.RootDomain == root && WatchListFootprint.IsSubdomainOf(h, root))
            .Select(h => new WatchListSubdomainDto(Guid.NewGuid(), h.Name, h.State, h.Addresses, false, h.FirstSeenAt, h.LastSeenAt))
            .ToList();
        return Task.FromResult(new PagedResult<WatchListSubdomainDto>(items, query.Page, query.PageSize, items.Count));
    }

    public Task<IReadOnlyDictionary<string, WatchListLocation>> GetLocationsAsync(IReadOnlyCollection<string> ips, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, WatchListLocation>>(
            Locations.Where(p => ips.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal));

    public Task<IReadOnlyList<WatchListItemDto>> ExportIdentifiersAsync(WatchListExportQuery query, int max, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WatchListItemDto>>(Identifiers.Take(max).ToList());
}

internal sealed class TestUser(Guid id) : ICurrentUser
{
    public Guid? UserId => id;

    public bool IsSuperAdmin => false;
}

internal sealed class TestOrganization(Guid? id) : ICurrentOrganization
{
    public Guid? OrganizationId => id;
}
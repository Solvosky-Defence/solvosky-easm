using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListAssetChartsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);

    private readonly FakeWatchListQueries _queries = new();

    public WatchListAssetChartsTests()
    {
        _queries.Hosts.AddRange(
        [
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "www.bank.in", AssetState.Active, ["9.9.9.9"], Now, Now),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "api.bank.in", AssetState.Active, ["8.8.8.8"], Now.AddDays(-2), Now),
            new WatchListHostRow("shop.com", AssetKind.Subdomain, "www.shop.com", AssetState.Active, ["8.8.8.8"], Now, Now),
        ]);
        _queries.Alerts.Add(new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.High, null, "bank.in", AssetKind.Subdomain, "api.bank.in", Now));
    }

    private static WatchListItemDto Item(string type, string value) =>
        new(Guid.NewGuid(), type, type, value, VerificationStatus.Verified, Now.AddDays(-5), Now.AddDays(-5), null, null, null, null);

    private static WatchListAssetLoader Loader(WatchListItemDto item, Guid? organization = null) =>
        new(new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(organization ?? Guid.NewGuid())), new OneItem(item));

    [Fact]
    public async Task Trends_OfADomain_CountOnlyWhatIsUnderIt()
    {
        var item = Item("domain", "bank.in");
        var trends = await new GetWatchListAssetTrendsHandler(Loader(item), _queries, new StubClock(Now))
            .HandleAsync(item.Id, new WatchListTrendsQuery { Days = 7 }, default);

        trends.Days.Count.ShouldBe(7);
        trends.Subdomains[^1].ShouldBe(2); // www.shop.com is another domain's
        trends.NewSubdomains[^1].ShouldBe(1);
        trends.OpenAlerts[^1].ShouldBe(1);
        trends.UrgentAlerts[^1].ShouldBe(1);
    }

    [Fact]
    public async Task Graph_OfAnIp_FansOutToTheHostsOnIt()
    {
        var item = Item("ip-address", "8.8.8.8");
        var node = await new GetWatchListAssetGraphHandler(Loader(item), _queries).HandleAsync(item.Id, default);

        node.Value.ShouldBe("8.8.8.8");
        node.Children.Select(c => c.Name).ShouldBe(new[] { "api.bank.in", "www.shop.com" });
        node.Children.ShouldAllBe(c => c.Kind == "host");
    }

    [Fact]
    public async Task OtherOrganisations_AreNotFound()
    {
        var item = Item("domain", "bank.in");
        await Should.ThrowAsync<NotFoundException>(() =>
            new GetWatchListAssetGraphHandler(Loader(item), _queries).HandleAsync(Guid.NewGuid(), default));
        var none = new WatchListAssetLoader(new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(null)), new OneItem(item));
        await Should.ThrowAsync<ForbiddenException>(() =>
            new GetWatchListAssetTrendsHandler(none, _queries, new StubClock(Now)).HandleAsync(item.Id, new WatchListTrendsQuery(), default));
    }

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class OneItem(WatchListItemDto item) : IWorkspaceQueries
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
}
using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListFoundSubdomainsTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private static WatchListTarget Target(string type, string value) => new(Guid.NewGuid(), type, value, VerificationStatus.Verified);

    private static WatchListHostRow Host(string name, string root, AssetState state = AssetState.Active, params string[] ips) =>
        new(root, AssetKind.Subdomain, name, state, ips, Day1, Day1.AddDays(1));

    private static readonly WatchListTarget[] Targets =
    [
        Target("domain", "bank.in"),
        Target("domain", "shop.com"),
        Target("subdomain", "pay.bank.in"),
        Target("subdomain", "new.bank.in"),
        Target("keyword", "bank"),
    ];

    private static readonly WatchListHostRow[] Hosts =
    [
        Host("www.bank.in", "bank.in", ips: ["9.9.9.9", "10.0.0.1"]),
        Host("pay.bank.in", "bank.in", AssetState.New),
        Host("old.shop.com", "shop.com", AssetState.Inactive),
        Host("shop.com", "shop.com"), // the domain itself is not a subdomain
        Host("x.other.in", "other.in"), // not watched
    ];

    [Fact]
    public void Build_ListsEverySubdomainWithItsMainDomain_AndAddedOnesNotFoundYet()
    {
        var rows = WatchListFoundSubdomains.Build(Targets, Hosts);

        rows.Select(r => r.Name).ShouldBe(new[] { "www.bank.in", "pay.bank.in", "old.shop.com", "new.bank.in" }, ignoreOrder: true);
        var www = rows.Single(r => r.Name == "www.bank.in");
        www.Domain.ShouldBe("bank.in");
        www.Addresses.ShouldBe(new[] { "9.9.9.9" }); // private address left out
        rows.Single(r => r.Name == "pay.bank.in").AddedAsIdentifier.ShouldBeTrue();
        var notFound = rows.Single(r => r.Name == "new.bank.in");
        (notFound.Domain, notFound.State, notFound.AddedAsIdentifier).ShouldBe(("bank.in", (AssetState?)null, true));
    }

    [Fact]
    public void ParentOf_PicksTheLongestMatchingDomain()
    {
        WatchListFoundSubdomains.ParentOf("a.b.bank.in", ["bank.in", "b.bank.in"]).ShouldBe("b.bank.in");
        WatchListFoundSubdomains.ParentOf("bank.in.evil.com", ["bank.in"]).ShouldBeNull();
    }

    [Fact]
    public void Filter_SearchesNameOrDomain_FiltersState_AndSorts()
    {
        var rows = WatchListFoundSubdomains.Build(Targets, Hosts);
        WatchListFoundSubdomainQuery Query(string? search = null, AssetState? state = null, string? sort = null) => new() { Search = search, State = state, Sort = sort };
        SortSpec Sort(string? sort) => SortSpec.Parse(sort, WatchListFoundSubdomainQuery.SortFields, "name", "name");

        WatchListFoundSubdomains.Filter(rows, Query("SHOP"), Sort(null)).ShouldHaveSingleItem().Name.ShouldBe("old.shop.com");
        WatchListFoundSubdomains.Filter(rows, Query(state: AssetState.New), Sort(null)).ShouldHaveSingleItem().Name.ShouldBe("pay.bank.in");
        WatchListFoundSubdomains.Filter(rows, Query(), Sort("-domain")).First().Domain.ShouldBe("shop.com");
        WatchListFoundSubdomains.Filter(rows, Query(), Sort("name")).Select(r => r.Name).First().ShouldBe("new.bank.in");
    }

    [Fact]
    public async Task Handler_PagesRows_RejectsUnknownSort_AndNeedsAnOrganisation()
    {
        var queries = new FakeWatchListQueries();
        queries.Targets.AddRange(Targets);
        queries.Hosts.AddRange(Hosts);
        var context = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(Guid.NewGuid()));
        var handler = new ListWatchListFoundSubdomainsHandler(context, queries);

        var page = await handler.HandleAsync(new WatchListFoundSubdomainQuery { PageSize = 2 }, default);
        page.TotalCount.ShouldBe(4);
        page.Items.Count.ShouldBe(2);

        await Should.ThrowAsync<ValidationException>(() => handler.HandleAsync(new WatchListFoundSubdomainQuery { Sort = "passwordHash" }, default));
        var none = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(null));
        await Should.ThrowAsync<ForbiddenException>(() => new ListWatchListFoundSubdomainsHandler(none, queries).HandleAsync(new WatchListFoundSubdomainQuery(), default));
    }
}
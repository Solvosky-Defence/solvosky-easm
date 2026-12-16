using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListGraphTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 15, 5, 0, 0, TimeSpan.Zero);

    private static readonly WatchListTarget Bank = new(Guid.NewGuid(), "domain", "bank.in", VerificationStatus.Verified);
    private static readonly WatchListTarget Shop = new(Guid.NewGuid(), "domain", "shop.com", VerificationStatus.Verified);
    private static readonly WatchListTarget Dns = new(Guid.NewGuid(), "ip-address", "8.8.8.8", VerificationStatus.Verified);

    private static WatchListHostRow Host(string name, string root, AssetState state = AssetState.Active, params string[] ips) =>
        new(root, AssetKind.Subdomain, name, state, ips, Seen, Seen);

    private static WatchListAlertRow Alert(FindingSeverity severity, string value, string root) =>
        new(Guid.NewGuid(), severity, null, root, AssetKind.Subdomain, value);

    private static readonly WatchListHostRow[] Hosts =
    [
        Host("www.bank.in", "bank.in", ips: ["9.9.9.9"]),
        Host("api.bank.in", "bank.in", ips: ["8.8.8.8"]),
        Host("old.bank.in", "bank.in", AssetState.Inactive, ips: ["1.1.1.1"]),
        Host("www.shop.com", "shop.com", ips: ["4.4.4.4"]),
    ];

    [Fact]
    public void RiskiestIdentifiersAndChildrenComeFirst()
    {
        var alerts = new[]
        {
            Alert(FindingSeverity.Low, "www.shop.com", "shop.com"),
            Alert(FindingSeverity.Low, "www.shop.com", "shop.com"),
            Alert(FindingSeverity.Critical, "api.bank.in", "bank.in"),
        };

        var graph = WatchListGraph.Build([Shop, Bank, Dns], Hosts, alerts);

        graph.IdentifiersTotal.ShouldBe(3);
        graph.Identifiers.Select(n => n.Value).ShouldBe(new[] { "bank.in", "shop.com", "8.8.8.8" });

        var bank = graph.Identifiers[0];
        bank.Alerts.Critical.ShouldBe(1);
        bank.Children.Select(c => c.Name).ShouldBe(new[] { "api.bank.in", "www.bank.in", "8.8.8.8", "9.9.9.9" });
        bank.Children[0].Alerts.Critical.ShouldBe(1);
        bank.Children.ShouldNotContain(c => c.Name == "old.bank.in"); // inactive hosts are not on the map
        (bank.Subdomains, bank.Addresses, bank.ChildrenTotal).ShouldBe((2, 2, 4));

        var dns = graph.Identifiers[2];
        dns.Children.ShouldHaveSingleItem().ShouldBe(new WatchListGraphChild("api.bank.in", "host", AssetState.Active, new WatchListAlertCounts(1, 0, 0, 0)));
    }

    [Fact]
    public void Caps_IdentifiersAndChildren_ButKeepsTheTotals()
    {
        var targets = Enumerable.Range(1, 20).Select(i => new WatchListTarget(Guid.NewGuid(), "domain", $"d{i:00}.in", VerificationStatus.Verified)).ToList();
        var hosts = Enumerable.Range(1, 30).Select(i => Host($"h{i:00}.d01.in", "d01.in")).ToList();

        var graph = WatchListGraph.Build(targets, hosts, []);

        graph.Identifiers.Count.ShouldBe(WatchListGraph.MaxIdentifiers);
        graph.IdentifiersTotal.ShouldBe(20);
        var busiest = graph.Identifiers[0];
        busiest.Value.ShouldBe("d01.in");
        busiest.Children.Count.ShouldBe(WatchListGraph.MaxChildren);
        busiest.ChildrenTotal.ShouldBe(30);
    }

    [Fact]
    public void Rank_PutsOneCriticalAboveManyLowerAlerts()
    {
        WatchListGraph.Rank(new WatchListAlertCounts(1, 0, 0, 0)).ShouldBeGreaterThan(WatchListGraph.Rank(new WatchListAlertCounts(0, 999, 999, 999)));
        WatchListGraph.Rank(WatchListAlertCounts.None).ShouldBe(0);
    }

    [Fact]
    public async Task Handler_NeedsAnOrganisation_AndReadsOnlyThroughTheQueries()
    {
        var queries = new FakeWatchListQueries();
        queries.Targets.Add(Bank);
        queries.Hosts.AddRange(Hosts);
        var context = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(Guid.NewGuid()));

        var graph = await new GetWatchListGraphHandler(context, queries).HandleAsync(default);
        graph.Identifiers.ShouldHaveSingleItem().Children.Count.ShouldBe(4);

        var none = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(null));
        await Should.ThrowAsync<ForbiddenException>(() => new GetWatchListGraphHandler(none, queries).HandleAsync(default));
    }
}
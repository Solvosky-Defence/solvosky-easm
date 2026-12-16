using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Application.WatchList.Spider;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListSpiderTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 15, 5, 0, 0, TimeSpan.Zero);

    private static readonly WatchListTarget Bank = new(Guid.NewGuid(), "domain", "bank.in", VerificationStatus.Verified, Seen);
    private static readonly WatchListTarget Shop = new(Guid.NewGuid(), "domain", "shop.com", VerificationStatus.Verified);
    private static readonly WatchListTarget Dns = new(Guid.NewGuid(), "ip-address", "8.8.8.8", VerificationStatus.Verified);
    private static readonly WatchListTarget Brand = new(Guid.NewGuid(), "keyword", "bank", VerificationStatus.Verified);

    private static WatchListHostRow Host(string name, string root, AssetState state = AssetState.Active, params string[] ips) =>
        new(root, name == root ? AssetKind.Domain : AssetKind.Subdomain, name, state, ips, Seen, Seen);

    private static WatchListAlertRow Alert(FindingSeverity severity, string value, string root, AssetKind kind = AssetKind.Subdomain) =>
        new(Guid.NewGuid(), severity, null, root, kind, value);

    private static readonly WatchListHostRow[] Hosts =
    [
        Host("bank.in", "bank.in", ips: ["9.9.9.9"]),
        Host("www.bank.in", "bank.in", ips: ["9.9.9.9", "10.0.0.1"]),
        Host("api.bank.in", "bank.in", AssetState.New, ips: ["8.8.8.8"]),
        Host("old.bank.in", "bank.in", AssetState.Inactive, ips: ["1.1.1.1"]),
        Host("www.shop.com", "shop.com", ips: ["4.4.4.4"]),
    ];

    private static readonly Dictionary<string, WatchListLocation> Locations = new(StringComparer.Ordinal)
    {
        ["9.9.9.9"] = new("19281", "Quad9", "Switzerland", "Zurich"),
        ["8.8.8.8"] = new("15169", "Google LLC", "United States", null),
    };

    [Fact]
    public void Root_ListsEveryIdentifierRiskiestFirstWithWhatIsUnderIt()
    {
        var alerts = new[]
        {
            Alert(FindingSeverity.Low, "www.shop.com", "shop.com"),
            Alert(FindingSeverity.Critical, "api.bank.in", "bank.in"),
        };

        var root = WatchListSpider.Root("Bank of Test", [Shop, Brand, Dns, Bank], Hosts, alerts);

        root.Organization.ShouldBe("Bank of Test");
        root.Alerts.Total.ShouldBe(2);
        root.Identifiers.Select(n => n.Label).ShouldBe(new[] { "bank.in", "shop.com", "8.8.8.8", "bank" });
        root.Identifiers[0].Key.ShouldBe(Bank.Id.ToString());
        root.Identifiers[0].LastScannedAt.ShouldBe(Seen);
        root.Identifiers[0].ChildrenTotal.ShouldBe(3); // main domain and two live subdomains, the inactive one left out
        root.Identifiers[2].ChildrenTotal.ShouldBe(1); // an IP opens to its network
        root.Identifiers[3].ChildrenTotal.ShouldBe(0); // a keyword has nothing to map
        root.Identifiers.ShouldAllBe(n => n.Children.Count == 0 && n.Kind == SpiderKinds.Identifier);
    }

    [Fact]
    public void Branch_OfADomain_GoesFromHostsToPublicIpsToTheirNetworks()
    {
        var alerts = new[]
        {
            Alert(FindingSeverity.High, "api.bank.in", "bank.in"),
            Alert(FindingSeverity.Critical, "9.9.9.9", "bank.in", AssetKind.IpAddress),
        };

        var branch = WatchListSpider.Branch(Bank, Hosts, alerts, Locations);

        branch.ChildrenTotal.ShouldBe(3);
        branch.Children.Select(c => c.Label).ShouldBe(new[] { "bank.in", "api.bank.in", "www.bank.in" }); // main domain first, then riskiest
        branch.Children[0].Kind.ShouldBe(SpiderKinds.Domain);
        branch.Children[0].Detail.ShouldBe("Main domain");
        branch.Children[1].IsNew.ShouldBeTrue(); // api.bank.in is still new
        branch.Children[1].Children.Single().IsNew.ShouldBeTrue(); // 8.8.8.8 is only on that new host
        branch.Children[2].IsNew.ShouldBeFalse();
        branch.Children[2].Children.Single().IsNew.ShouldBeFalse(); // 9.9.9.9 is also on older hosts
        branch.Children[1].Alerts.High.ShouldBe(1);

        var www = branch.Children[2];
        www.Children.Select(c => c.Label).ShouldBe(new[] { "9.9.9.9" }); // the private address is not drawn
        var ip = www.Children[0];
        ip.Kind.ShouldBe(SpiderKinds.Address);
        ip.Alerts.Critical.ShouldBe(1);
        ip.Detail.ShouldBe("Switzerland");
        ip.Children.Single().ShouldSatisfyAllConditions(
            n => n.Kind.ShouldBe(SpiderKinds.Network),
            n => n.Label.ShouldBe("AS19281"),
            n => n.Detail.ShouldBe("Quad9 · Zurich, Switzerland"),
            n => n.ChildrenTotal.ShouldBe(0));
    }

    [Fact]
    public void Branch_OfAnIpOrKeyword_OpensToItsNetworkOrNothing()
    {
        var ip = WatchListSpider.Branch(Dns, [], [], Locations);
        ip.Children.Single().Label.ShouldBe("AS15169");

        WatchListSpider.Branch(Dns, [], [], new Dictionary<string, WatchListLocation>()).Children.ShouldBeEmpty();
        WatchListSpider.Branch(Brand, Hosts, [], Locations).ShouldSatisfyAllConditions(
            n => n.Children.ShouldBeEmpty(),
            n => n.ChildrenTotal.ShouldBe(0));
    }

    [Fact]
    public void AnIpWithoutALookupSaysSoAndHasNoNetwork()
    {
        var branch = WatchListSpider.Branch(Shop, Hosts, [], Locations);
        var ip = branch.Children.Single().Children.Single();
        ip.Label.ShouldBe("4.4.4.4");
        ip.Detail.ShouldBe("Location not looked up yet");
        ip.ChildrenTotal.ShouldBe(0);
    }

    [Fact]
    public void Lists_AreCappedButTheTotalIsKept()
    {
        var many = Enumerable.Range(0, WatchListSpider.MaxHosts + 5)
            .Select(i => Host($"h{i:D3}.bank.in", "bank.in", ips: ["9.9.9.9"]))
            .ToList();

        var branch = WatchListSpider.Branch(Bank, many, [], Locations);

        branch.ChildrenTotal.ShouldBe(WatchListSpider.MaxHosts + 5);
        branch.Children.Count.ShouldBe(WatchListSpider.MaxHosts);
    }

    [Fact]
    public void AsnLabel_AddsTheAsPrefixToNumbers()
    {
        WatchListSpider.AsnLabel("13335").ShouldBe("AS13335");
        WatchListSpider.AsnLabel("as13335").ShouldBe("AS13335");
        WatchListSpider.AddressesOf(Hosts).ShouldBe(new[] { "9.9.9.9", "8.8.8.8", "4.4.4.4" }, ignoreOrder: true);
    }

    [Fact]
    public async Task Handlers_ReadOnlyTheOrganisationsOwnData()
    {
        var queries = new FakeWatchListQueries();
        queries.Targets.Add(Bank);
        queries.Hosts.AddRange(Hosts);
        foreach (var (ip, location) in Locations)
        {
            queries.Locations[ip] = location;
        }

        var context = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(Guid.NewGuid()));
        var root = await new GetWatchListSpiderHandler(context, queries).HandleAsync(default);
        root.Identifiers.Single().ChildrenTotal.ShouldBe(3);

        var item = new WatchListItemDto(Bank.Id, "domain", "Domain", "bank.in", VerificationStatus.Verified, Seen, Seen, null, null, null, null);
        var branch = new GetWatchListSpiderBranchHandler(new WatchListAssetLoader(context, new OneWatchListItem(item)), queries);
        (await branch.HandleAsync(Bank.Id, default)).Children.Count.ShouldBe(3);
        await Should.ThrowAsync<NotFoundException>(() => branch.HandleAsync(Guid.NewGuid(), default));

        var none = new WorkspaceContext(new TestUser(Guid.NewGuid()), new TestOrganization(null));
        await Should.ThrowAsync<ForbiddenException>(() => new GetWatchListSpiderHandler(none, queries).HandleAsync(default));
    }
}
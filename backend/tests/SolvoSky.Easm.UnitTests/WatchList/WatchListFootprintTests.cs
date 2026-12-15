using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListFootprintTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day2 = Day1.AddDays(1);

    private static WatchListHostRow Host(string name, string root, AssetState state = AssetState.Active, AssetKind kind = AssetKind.Subdomain, DateTimeOffset? seen = null, params string[] ips) =>
        new(root, kind, name, state, ips, Day1, seen ?? Day1);

    private static WatchListTarget Target(string type, string value, VerificationStatus status = VerificationStatus.Verified) =>
        new(Guid.NewGuid(), type, value, status);

    [Fact]
    public void Counts_LiveSubdomainsBelowTheIdentifier_AndTheirPublicAddresses()
    {
        var hosts = new[]
        {
            Host("bank.in", "bank.in", kind: AssetKind.Domain, ips: ["9.9.9.9"]),
            Host("bank.in", "bank.in", ips: ["9.9.9.9"]), // the identifier itself is not a subdomain
            Host("www.bank.in", "bank.in", ips: ["9.9.9.9", "10.0.0.5"]), // private address left out
            Host("api.bank.in", "bank.in", AssetState.New, ips: ["2001:4860:4860::8888"]),
            Host("old.bank.in", "bank.in", AssetState.Inactive, ips: ["4.4.4.4"]), // inactive: not counted
            Host("other.example.com", "example.com", ips: ["8.8.8.8"]),
        };

        var counts = WatchListFootprint.CountsFor(Target("domain", "bank.in"), hosts);

        counts.Subdomains.ShouldBe(2);
        counts.Addresses.ShouldBe(2);
    }

    [Fact]
    public void Counts_ForAddressAndOtherTypes()
    {
        WatchListFootprint.CountsFor(Target("ip-address", "8.8.8.8"), []).ShouldBe(new WatchListCounts(null, 1));
        WatchListFootprint.CountsFor(Target("ip-address", "192.168.1.1"), []).ShouldBe(new WatchListCounts(null, 0));
        WatchListFootprint.CountsFor(Target("keyword", "acme"), []).ShouldBe(new WatchListCounts(null, null));
    }

    [Fact]
    public void Summary_CountsStatuses_SubdomainStates_AndDistinctAddresses()
    {
        var targets = new[]
        {
            Target("domain", "bank.in"),
            Target("subdomain", "pay.bank.in", VerificationStatus.Pending),
            Target("ip-address", "8.8.8.8"),
            Target("domain", "nope.in", VerificationStatus.Rejected),
        };
        var hosts = new[]
        {
            Host("www.bank.in", "bank.in", ips: ["9.9.9.9"]),
            Host("api.bank.in", "bank.in", AssetState.New, ips: ["9.9.9.9"]),
            Host("old.bank.in", "bank.in", AssetState.Inactive, ips: ["4.4.4.4"]),
            Host("v1.pay.bank.in", "pay.bank.in", ips: ["8.8.8.8"]),
            Host("x.unlisted.in", "unlisted.in", ips: ["1.1.1.1"]),
        };

        var summary = WatchListFootprint.Summarise(targets, hosts);
        (summary.Identifiers, summary.Verified, summary.Pending, summary.Rejected).ShouldBe((4, 2, 1, 1));
        (summary.Subdomains, summary.NewSubdomains, summary.InactiveSubdomains, summary.Addresses).ShouldBe((3, 1, 1, 2));
        summary.Groups[WatchListGroups.Domains].ShouldBe(2);
        summary.Groups[WatchListGroups.Subdomains].ShouldBe(1);
        summary.Groups[WatchListGroups.IpAddresses].ShouldBe(1);
        summary.Groups[WatchListGroups.Bin].ShouldBe(0);
    }

    [Fact]
    public void Group_ListsHostsPerAddress_SortedAndLatestSeen()
    {
        var groups = WatchListFootprint.Group(
        [
            Host("www.bank.in", "bank.in", seen: Day1, ips: ["9.9.9.9"]),
            Host("api.bank.in", "bank.in", seen: Day2, ips: ["9.9.9.9", "::ffff:not-an-ip"]),
            Host("old.bank.in", "bank.in", AssetState.Inactive, ips: ["4.4.4.4"]),
        ]);

        var group = groups.ShouldHaveSingleItem();
        group.Ip.ShouldBe("9.9.9.9");
        group.Version.ShouldBe("IPv4");
        group.Hosts.ShouldBe(new[] { "api.bank.in", "www.bank.in" });
        group.LastSeenAt.ShouldBe(Day2);
    }

    [Fact]
    public void Filter_SearchesAddressesAndHosts_AndSortsNumerically()
    {
        var groups = new[]
        {
            new WatchListAddressGroup("10.0.0.10", "IPv4", ["a.bank.in"], null),
            new WatchListAddressGroup("2001:db8::1", "IPv6", ["b.bank.in", "c.bank.in"], null),
            new WatchListAddressGroup("10.0.0.9", "IPv4", ["mail.bank.in"], null),
        };

        WatchListFootprint.Filter(groups, null, "ip").Select(g => g.Ip).ShouldBe(new[] { "10.0.0.9", "10.0.0.10", "2001:db8::1" });
        WatchListFootprint.Filter(groups, null, "-hosts").First().Ip.ShouldBe("2001:db8::1");
        WatchListFootprint.Filter(groups, "MAIL", "ip").ShouldHaveSingleItem().Ip.ShouldBe("10.0.0.9");
    }

    [Fact]
    public void AddressIdentifier_GroupsTheOrganisationsHostsOnIt()
    {
        var group = WatchListFootprint.GroupForAddress("8.8.8.8",
        [
            Host("dns.bank.in", "bank.in", seen: Day2, ips: ["8.8.8.8"]),
            Host("gone.bank.in", "bank.in", AssetState.Inactive, ips: ["8.8.8.8"]),
        ]);

        group.ShouldNotBeNull();
        group.Hosts.ShouldBe(new[] { "dns.bank.in" });
        group.LastSeenAt.ShouldBe(Day2);
        WatchListFootprint.GroupForAddress("127.0.0.1", []).ShouldBeNull();
    }

    [Fact]
    public void ToDto_ListsAtMostTenHosts_ButCountsAll()
    {
        var hosts = Enumerable.Range(1, 12).Select(i => $"h{i:00}.bank.in").ToList();
        var dto = WatchListFootprint.ToDto(new WatchListAddressGroup("8.8.8.8", "IPv4", hosts, null), new WatchListLocation("AS15169", "Google LLC", "United States", null));

        dto.HostCount.ShouldBe(12);
        dto.Hosts.Count.ShouldBe(WatchListFootprint.MaxHostsListed);
        dto.Asn.ShouldBe("AS15169");
        dto.City.ShouldBeNull();
    }

    [Fact]
    public void Groups_CountEveryTab_AndAppUrlsCoverBothStores()
    {
        var counts = WatchListGroups.Count(["android-app-url", "ios-app-url", "keyword", "unknown-type"]);

        counts.Keys.ShouldBe(WatchListGroups.All.Select(g => g.Key));
        counts[WatchListGroups.AppUrls].ShouldBe(2);
        counts[WatchListGroups.Keywords].ShouldBe(1);
        counts.Values.Sum().ShouldBe(3); // a type with no tab is not shown in any tab
        WatchListGroups.TypesOf("nope").ShouldBeEmpty();
        WatchListGroups.IsKnown(WatchListGroups.EmailIds).ShouldBeTrue();
        WatchListGroups.IsKnown("passwords").ShouldBeFalse();
    }
}
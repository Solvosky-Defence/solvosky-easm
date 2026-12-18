using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListInsightsTests
{
    private static readonly WatchListTarget Domain = new(Guid.NewGuid(), "domain", "bank.in", VerificationStatus.Verified);
    private static readonly WatchListTarget Address = new(Guid.NewGuid(), "ip-address", "8.8.8.8", VerificationStatus.Verified);
    private static readonly WatchListTarget Keyword = new(Guid.NewGuid(), "keyword", "bank", VerificationStatus.Verified);

    private static WatchListAlertRow Alert(FindingSeverity severity, Guid? identifier, string root, AssetKind kind, string value, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), severity, identifier, root, kind, value);

    [Fact]
    public void Alerts_BelongByIdentifier_RootDomain_OrTheAddressItself()
    {
        Guid repeated = Guid.NewGuid();
        var rows = new[]
        {
            Alert(FindingSeverity.Critical, null, "bank.in", AssetKind.Subdomain, "www.bank.in"),
            Alert(FindingSeverity.High, Domain.Id, "203.0.113.5", AssetKind.IpAddress, "203.0.113.5"), // open port found under the domain
            Alert(FindingSeverity.Medium, null, "8.8.8.8", AssetKind.IpAddress, "8.8.8.8", repeated),
            Alert(FindingSeverity.Medium, null, "8.8.8.8", AssetKind.IpAddress, "8.8.8.8", repeated), // same alert twice
            Alert(FindingSeverity.Low, null, "8.8.8.8", AssetKind.Domain, "8.8.8.8"), // a name, not the address
            Alert(FindingSeverity.Low, null, "elsewhere.in", AssetKind.Domain, "elsewhere.in"),
        };

        WatchListInsights.AlertsFor(Domain, rows).ShouldBe(new WatchListAlertCounts(1, 1, 0, 0));
        WatchListInsights.AlertsFor(Address, rows).ShouldBe(new WatchListAlertCounts(0, 0, 1, 0));
        WatchListInsights.AlertsFor(Keyword, rows).ShouldBe(WatchListAlertCounts.None);

        var all = WatchListInsights.AlertsForAll([Domain, Address, Keyword], rows);
        all.ShouldBe(new WatchListAlertCounts(1, 1, 1, 0));
        all.Total.ShouldBe(3);
    }

    [Fact]
    public void Discovery_CountsNewSubdomainsPerIndiaDay_ForThirtyDays()
    {
        var today = new DateOnly(2026, 12, 15);
        static WatchListHostRow Host(string name, DateTimeOffset firstSeen) =>
            new("bank.in", AssetKind.Subdomain, name, AssetState.Active, [], firstSeen, firstSeen);

        var trend = WatchListInsights.Discovery(
        [
            Host("a.bank.in", new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero)), // 15 Dec 00:30 IST
            Host("b.bank.in", new DateTimeOffset(2026, 12, 15, 5, 0, 0, TimeSpan.Zero)),
            Host("c.bank.in", new DateTimeOffset(2026, 11, 16, 5, 0, 0, TimeSpan.Zero)), // first day of the window
            Host("d.bank.in", new DateTimeOffset(2026, 11, 1, 5, 0, 0, TimeSpan.Zero)), // too old
            new WatchListHostRow("bank.in", AssetKind.Domain, "bank.in", AssetState.Active, [], DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch),
        ], today);

        trend.Count.ShouldBe(30);
        trend[0].ShouldBe(new WatchListTrendPoint(new DateOnly(2026, 11, 16), 1));
        trend[^1].ShouldBe(new WatchListTrendPoint(today, 2));
        trend.Sum(p => p.Subdomains).ShouldBe(3);
    }

    [Fact]
    public void Locations_RankNetworksAndCountries_FallingBackToAsn()
    {
        var locations = new Dictionary<string, WatchListLocation>
        {
            ["1.1.1.1"] = new("AS13335", "Cloudflare, Inc.", "United States", null),
            ["1.0.0.1"] = new("AS13335", "cloudflare, inc.", "United States", null),
            ["8.8.8.8"] = new("AS15169", null, "United States", null),
            ["9.9.9.9"] = new(null, null, null, null),
        };

        var (networks, countries) = WatchListInsights.Locations(["1.1.1.1", "1.0.0.1", "8.8.8.8", "9.9.9.9", "4.4.4.4"], locations);

        networks.ShouldBe(new[] { new WatchListCount("Cloudflare, Inc.", 2), new WatchListCount("AS15169", 1) });
        countries.ShouldBe(new[] { new WatchListCount("United States", 3) });
    }
}
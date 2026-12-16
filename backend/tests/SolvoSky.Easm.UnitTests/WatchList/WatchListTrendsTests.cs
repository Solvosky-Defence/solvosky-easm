using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListTrendsTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    /// <summary>Noon India time on a day of December 2026.</summary>
    private static DateTimeOffset On(int day) => new(2026, 12, day, 6, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Running_CountsEverythingStartedOnOrBeforeEachDay()
    {
        var range = new[] { Today.AddDays(-2), Today.AddDays(-1), Today };
        WatchListTrends.Running(range, [Today.AddDays(-5), Today.AddDays(-1), Today, Today]).ShouldBe(new[] { 1, 2, 4 });
        WatchListTrends.Running(range, []).ShouldBe(new[] { 0, 0, 0 });
        WatchListTrends.Daily(range, [Today.AddDays(-5), Today, Today]).ShouldBe(new[] { 0, 0, 2 });
    }

    [Fact]
    public void Build_GivesDailyTotalsForAssetsGroupsHostsAndAlerts()
    {
        var targets = new[]
        {
            new WatchListTarget(Guid.NewGuid(), "domain", "bank.in", VerificationStatus.Verified, null, On(10), On(14)),
            new WatchListTarget(Guid.NewGuid(), "keyword", "bank", VerificationStatus.Pending, null, On(15)),
            new WatchListTarget(Guid.NewGuid(), "ip-address", "8.8.8.8", VerificationStatus.Verified, null, On(16), On(16)),
        };
        var hosts = new[]
        {
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "www.bank.in", AssetState.Active, ["9.9.9.9"], On(14), On(16)),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "api.bank.in", AssetState.New, ["9.9.9.9", "10.0.0.1"], On(16), On(16)),
            new WatchListHostRow("bank.in", AssetKind.Subdomain, "old.bank.in", AssetState.Inactive, ["1.1.1.1"], On(1), On(2)),
        };
        var alerts = new[]
        {
            new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.Critical, null, "bank.in", AssetKind.Subdomain, "www.bank.in", On(15)),
            new WatchListAlertRow(Guid.NewGuid(), FindingSeverity.Low, null, "bank.in", AssetKind.Subdomain, "api.bank.in", On(16)),
        };

        var trends = WatchListTrends.Build(targets, hosts, alerts, Today, 3); // 14, 15, 16 Dec

        trends.Days.ShouldBe(new[] { new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15), Today });
        trends.Assets.ShouldBe(new[] { 1, 2, 3 });
        trends.Verified.ShouldBe(new[] { 1, 1, 2 });
        trends.Groups[WatchListGroups.Keywords].ShouldBe(new[] { 0, 1, 1 });
        trends.Groups[WatchListGroups.Domains].ShouldBe(new[] { 1, 1, 1 });
        trends.Subdomains.ShouldBe(new[] { 1, 1, 2 }); // the inactive one is not counted
        trends.Addresses.ShouldBe(new[] { 1, 1, 2 }); // 9.9.9.9 from 14 Dec, 8.8.8.8 added 16 Dec; private left out
        trends.OpenAlerts.ShouldBe(new[] { 0, 1, 2 });
        trends.UrgentAlerts.ShouldBe(new[] { 0, 1, 1 });
        trends.NewSubdomains.ShouldBe(new[] { 1, 0, 1 });
    }

    [Fact]
    public void Query_AllowsOnlySevenThirtyOrNinetyDays()
    {
        var validator = new WatchListTrendsQueryValidator();
        validator.Validate(new WatchListTrendsQuery { Days = 30 }).IsValid.ShouldBeTrue();
        validator.Validate(new WatchListTrendsQuery { Days = 365 }).IsValid.ShouldBeFalse();
    }
}
using SolvoSky.Easm.Application.WatchList;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListRiskTests
{
    [Fact]
    public void Rank_PutsOneCriticalAboveManyLowerAlerts()
    {
        WatchListRisk.Rank(new WatchListAlertCounts(1, 0, 0, 0)).ShouldBeGreaterThan(WatchListRisk.Rank(new WatchListAlertCounts(0, 999, 999, 999)));
        WatchListRisk.Rank(new WatchListAlertCounts(0, 1, 0, 0)).ShouldBeGreaterThan(WatchListRisk.Rank(new WatchListAlertCounts(0, 0, 999, 999)));
        WatchListRisk.Rank(WatchListAlertCounts.None).ShouldBe(0);
    }
}
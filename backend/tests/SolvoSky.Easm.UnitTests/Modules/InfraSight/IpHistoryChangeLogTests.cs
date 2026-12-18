using System.Text.Json;

using SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

namespace SolvoSky.Easm.UnitTests.Modules.InfraSight;

public sealed class IpHistoryChangeLogTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    [Fact]
    public void FirstScan_StartsTheLogFromTheHistoryAlreadyHeld()
    {
        var changes = ChangeLog.Next(null, "192.0.2.20", "Singapore, Singapore", "192.0.2.10", "2026-12-10", "Mumbai, India", "2026-12-10", Today);

        changes.Count.ShouldBe(2);
        changes.ShouldContain(new IpTrackingChange(ChangeLog.IpChange, "192.0.2.10", "192.0.2.20", "2026-12-10"));
        changes.ShouldContain(new IpTrackingChange(ChangeLog.LocationChange, "Mumbai, India", "Singapore, Singapore", "2026-12-10"));
    }

    [Fact]
    public void LaterScan_AddsTheIpAndLocationChangesSinceThePreviousScanToTheTop()
    {
        var earlier = new LocationTrail("Mumbai, India", null, null)
        {
            CurrentIp = "192.0.2.10",
            Changes = [new IpTrackingChange(ChangeLog.IpChange, "192.0.2.1", "192.0.2.10", "2026-11-01")],
        };

        var changes = ChangeLog.Next(earlier, "192.0.2.20", "Singapore, Singapore", null, null, null, null, Today);

        changes.Count.ShouldBe(3);
        changes[0].Detected.ShouldBe("2026-12-18");
        changes.Take(2).Select(c => c.Type).ShouldBe([ChangeLog.IpChange, ChangeLog.LocationChange], ignoreOrder: true);
        changes[2].Previous.ShouldBe("192.0.2.1");
    }

    [Fact]
    public void NothingChanged_KeepsTheLogAndAnUnknownLocationIsNotAChange()
    {
        var earlier = new LocationTrail("Mumbai, India", null, null) { CurrentIp = "192.0.2.10", Changes = [] };

        ChangeLog.Next(earlier, "192.0.2.10", "Unknown", null, null, null, null, Today).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, "No changes")]
    [InlineData(1, "1 change")]
    [InlineData(3, "3 changes")]
    public void Label_CountsTheChanges(int count, string label) => ChangeLog.Label(count).ShouldBe(label);

    [Fact]
    public void Read_KeepsOnlyWellFormedStoredChanges()
    {
        using var document = JsonDocument.Parse("""
            {"changes":[
              {"type":"IP change","previous":"192.0.2.10","current":"192.0.2.20","detected":"2026-12-18"},
              {"type":"Other","previous":"a","current":"b","detected":"2026-12-18"},
              {"type":"Location change","previous":"Mumbai, India","current":"Singapore, Singapore","detected":"yesterday"}
            ]}
            """);

        ChangeLog.Read(document.RootElement).ShouldBe([new IpTrackingChange(ChangeLog.IpChange, "192.0.2.10", "192.0.2.20", "2026-12-18")]);
    }
}
public sealed class IpHistoryOlderRowTests
{
    [Theory]
    [InlineData("""{"profile":{"currentIp":"13.225.5.82","previousIp":"108.159.28.95","location":"Mumbai, India","previousLocation":"Lohogaon, India"}}""", 2)]
    [InlineData("""{"profile":{"currentIp":"13.225.5.82","previousIp":"108.159.28.95","location":"Mumbai, India"}}""", 1)]
    [InlineData("""{"profile":{"currentIp":"13.225.5.82","location":"Mumbai, India"}}""", 0)]
    [InlineData("not json", 0)]
    public void ChangesFromProfile_CountsWhatTheOlderRowAlreadyShows(string evidence, int expected) =>
        SolvoSky.Easm.Application.Modules.InfraSight.HistoricIpColumns.ChangesFromProfile(evidence).ShouldBe(expected);
}
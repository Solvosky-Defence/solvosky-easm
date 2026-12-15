using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.UnitTests.Admin.History;

public sealed class ScanSummaryBuilderTests
{
    private static readonly DateTimeOffset MonthStart = new(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(5.5));

    private static ScanSummaryRow Row(string module, ScanStatus status, DateTimeOffset at, int seconds = 60, int opened = 0, int fixedCount = 0) =>
        new(module, status, at, at, status is ScanStatus.Queued or ScanStatus.Running ? null : at.AddSeconds(seconds), opened, fixedCount);

    [Fact]
    public void Totals_CountEveryResult_AndThisMonthUsesIndiaTime()
    {
        var rows = new[]
        {
            Row("assetscope", ScanStatus.Succeeded, MonthStart.AddDays(2), opened: 3),
            Row("assetscope", ScanStatus.Failed, MonthStart.AddMinutes(-1)), // 30 Nov, 23:59 IST: last month
            Row("mailshield", ScanStatus.Partial, MonthStart.AddDays(5)),
            Row("mailshield", ScanStatus.Skipped, MonthStart.AddDays(6)),
            Row("surfacewatch", ScanStatus.Running, MonthStart.AddDays(7)),
            Row("surfacewatch", ScanStatus.Cancelled, MonthStart.AddDays(1)),
        };

        var summary = ScanSummaryBuilder.Build(rows, MonthStart);

        summary.Total.ShouldBe(6);
        (summary.Succeeded, summary.Partial, summary.Failed, summary.Cancelled, summary.Skipped, summary.Active).ShouldBe((1, 1, 1, 1, 1, 1));
        summary.ThisMonth.ShouldBe(5);
        summary.LastScanAt.ShouldBe(MonthStart.AddDays(7));
    }

    [Fact]
    public void Modules_HaveCounts_TheLatestScan_AverageTime_AndAlertCounts()
    {
        var rows = new[]
        {
            Row("assetscope", ScanStatus.Succeeded, MonthStart, seconds: 60, opened: 2, fixedCount: 1),
            Row("assetscope", ScanStatus.Failed, MonthStart.AddDays(1), seconds: 120, opened: 1),
            Row("mailshield", ScanStatus.Running, MonthStart.AddDays(2)),
        };

        var modules = ScanSummaryBuilder.Build(rows, MonthStart).Modules;

        modules.Select(m => m.ModuleCode).ShouldBe(["mailshield", "assetscope"]); // most recent first
        var assets = modules.Single(m => m.ModuleCode == "assetscope");
        (assets.Scans, assets.Succeeded, assets.Failed).ShouldBe((2, 1, 1));
        assets.LastStatus.ShouldBe(ScanStatus.Failed);
        assets.AverageSeconds.ShouldBe(90);
        (assets.FindingsOpened, assets.FindingsResolved).ShouldBe((3, 1));
        modules.Single(m => m.ModuleCode == "mailshield").AverageSeconds.ShouldBeNull(); // still running
    }

    [Fact]
    public void NoScans_GiveAnEmptySummary()
    {
        var summary = ScanSummaryBuilder.Build([], MonthStart);

        summary.Total.ShouldBe(0);
        summary.LastScanAt.ShouldBeNull();
        summary.Modules.ShouldBeEmpty();
    }
}
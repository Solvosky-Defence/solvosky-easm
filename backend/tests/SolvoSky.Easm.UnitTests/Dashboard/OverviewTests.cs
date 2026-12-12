using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.Dashboard;

/// <summary>Overview page: the security rating, counting only subscribed modules, and the 30-day activity.</summary>
public sealed class OverviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 6, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 0, 0, 0, 10, 100, "A")]
    [InlineData(0, 0, 0, 3, 10, 99, "A")]
    [InlineData(1, 0, 0, 0, 106, 69, "D")]
    [InlineData(0, 2, 0, 0, 106, 84, "B")]
    [InlineData(34, 126, 143, 289, 106, 20, "F")]
    [InlineData(500, 500, 500, 500, 10, 0, "F")]
    public void TheRating_FallsWithRiskPerAsset(int critical, int high, int medium, int low, int assets, int score, string grade)
    {
        var rating = PostureScore.Rate(new SeverityCountsDto(critical, high, medium, low), assets);

        rating.Score.ShouldBe(score);
        rating.Grade.ShouldBe(grade);
    }

    [Fact]
    public void TheSameFindings_WeighLess_OnABiggerAttackSurface() =>
        PostureScore.Rate(new SeverityCountsDto(0, 0, 10, 40), 500).Score
            .ShouldBeGreaterThan(PostureScore.Rate(new SeverityCountsDto(0, 0, 10, 40), 10).Score);

    [Fact]
    public void ACriticalFinding_CapsTheScore_HoweverBigTheSurface()
    {
        PostureScore.Rate(new SeverityCountsDto(1, 0, 0, 0), 100_000).Score.ShouldBe(69);
        PostureScore.Rate(new SeverityCountsDto(4, 0, 0, 0), 100_000).Score.ShouldBe(63);
        PostureScore.Cap(new SeverityCountsDto(100, 0, 0, 0)).ShouldBe(20);
        PostureScore.Cap(new SeverityCountsDto(0, 3, 0, 0)).ShouldBe(83);
    }

    [Fact]
    public void OnlySubscribedModules_Count_AndARatingNeedsAFinishedScan()
    {
        var data = Data(
            open: [new("assetscope", FindingSeverity.High, 2), new("vulnintel", FindingSeverity.Critical, 4)],
            scans: [new("assetscope", Now.AddHours(-3))]);

        var overview = OverviewBuilder.Build([Module("assetscope"), Module("surfacewatch")], data, Now);

        overview.Open.ShouldBe(new SeverityCountsDto(0, 2, 0, 0)); // vulnintel is not in the subscription
        overview.Rating.ShouldNotBeNull().Score.ShouldBe(PostureScore.Rate(new SeverityCountsDto(0, 2, 0, 0), 12).Score);
        overview.LastScanAt.ShouldBe(Now.AddHours(-3));
        overview.Modules.Single(m => m.Code == "assetscope").Rating.ShouldNotBeNull();
        overview.Modules.Single(m => m.Code == "surfacewatch").Rating.ShouldBeNull(); // not scanned yet
        overview.Modules.Single(m => m.Code == "assetscope").FirstPage.ShouldBe("assetscope-page");
    }

    [Fact]
    public void BeforeTheFirstScan_ThereIsNoRating() =>
        OverviewBuilder.Build([Module("assetscope")], Data(), Now).Rating.ShouldBeNull();

    [Fact]
    public void Activity_IsCountedPerDay_ForThirtyDays()
    {
        var data = Data(lives:
        [
            new("assetscope", FindingSeverity.High, Now.AddHours(-1), null, false),
            new("assetscope", FindingSeverity.Low, Now.AddDays(-2), null, false),
            new("assetscope", FindingSeverity.Critical, Now.AddDays(-10), Now.AddHours(-2), true), // fixed today
            new("assetscope", FindingSeverity.Medium, Now.AddDays(-40), Now.AddDays(-5), false), // accepted as a risk
        ]);

        var overview = OverviewBuilder.Build([Module("assetscope")], data, Now);

        overview.Trend.Count.ShouldBe(OverviewBuilder.TrendDays);
        var today = overview.Trend[^1];
        today.Day.ShouldBe(new DateOnly(2026, 12, 12));
        (today.Opened, today.Resolved).ShouldBe((1, 1));
        today.Open.ShouldBe(new SeverityCountsDto(0, 1, 0, 1));
        overview.Trend[^7].Open.ShouldBe(new SeverityCountsDto(1, 0, 1, 0)); // 6 Dec: the risk was still open
        overview.Trend[0].Open.ShouldBe(new SeverityCountsDto(0, 0, 1, 0)); // 13 Nov: only the old finding
        overview.NewLast7Days.ShouldBe(2);
        overview.ResolvedLast30Days.ShouldBe(1); // only fixed findings count, not accepted risks
    }

    [Fact]
    public void TopRisks_ComeOnlyFromSubscribedModules()
    {
        var data = Data(top:
        [
            new(Guid.NewGuid(), "VI-CV-2612-0001", "CVE on host", FindingSeverity.Critical, "vulnintel", "vulnerabilities", Now),
            new(Guid.NewGuid(), "AS-SD-2612-0001", "New subdomain", FindingSeverity.High, "assetscope", "subdomain-mapper", Now),
        ]);

        OverviewBuilder.Build([Module("assetscope")], data, Now).TopRisks.ShouldHaveSingleItem().Reference.ShouldBe("AS-SD-2612-0001");
    }

    private static ModuleDto Module(string code) =>
        new(code, code, null, code, code, "Active", 10, [new SubModuleDto($"{code}-page", "Page", $"{code}-page", "Active", 10, [])]);

    private static OverviewData Data(
        OpenCountRow[]? open = null,
        ModuleScanRow[]? scans = null,
        FindingLife[]? lives = null,
        TopRiskDto[]? top = null) =>
        new(open ?? [], scans ?? [], 12, lives ?? [], top ?? []);
}
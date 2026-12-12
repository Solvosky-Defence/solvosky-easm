using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.Dashboard;

/// <summary>Overview insights: renewals due, recent changes, most exposed hosts and findings age – subscribed modules only.</summary>
public sealed class InsightsTests
{
    // 12 Dec 2026, 11:30 in India.
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 6, 0, 0, TimeSpan.Zero);

    private static readonly ModuleDto[] All = [Module("assetscope", "subdomain-mapper", "whois-watchguard"), Module("surfacewatch", "certpulse", "open-ports"), Module("vulnintel", "vulnerabilities")];

    [Theory]
    [InlineData(-1, ExpiryUrgency.Expired)]
    [InlineData(0, ExpiryUrgency.Critical)]
    [InlineData(7, ExpiryUrgency.Critical)]
    [InlineData(8, ExpiryUrgency.Warning)]
    [InlineData(30, ExpiryUrgency.Warning)]
    [InlineData(45, ExpiryUrgency.Healthy)]
    public void Renewals_AreColouredByDaysLeft(int days, ExpiryUrgency urgency) =>
        InsightsBuilder.UrgencyOf(days).ShouldBe(urgency);

    [Fact]
    public void Renewals_ShowCertificatesWithinAMonth_AndDomainsWithinTwoMonths_SoonestFirst()
    {
        var data = new InsightsData(
            [
                new(ExpiryKind.Certificate, "www.bank.in", Now.AddDays(3)),
                new(ExpiryKind.Certificate, "old.bank.in", Now.AddDays(-2)),
                new(ExpiryKind.Certificate, "far.bank.in", Now.AddDays(45)), // later than a month: not shown
                new(ExpiryKind.Domain, "bank.in", Now.AddDays(50)),
            ],
            [],
            [],
            []);

        var expiring = InsightsBuilder.Build(All, data, Now).Expiring;

        expiring.Select(e => (e.Name, e.Urgency)).ShouldBe(
        [
            ("old.bank.in", ExpiryUrgency.Expired),
            ("www.bank.in", ExpiryUrgency.Critical),
            ("bank.in", ExpiryUrgency.Healthy),
        ]);
        expiring[1].DaysLeft.ShouldBe(3);
        expiring[2].SubModuleCode.ShouldBe("whois-watchguard");
    }

    [Fact]
    public void Renewals_NeedTheirModuleInTheSubscription()
    {
        var data = new InsightsData([new(ExpiryKind.Certificate, "www.bank.in", Now.AddDays(3))], [], [], []);

        InsightsBuilder.Build([Module("assetscope", "whois-watchguard")], data, Now).Expiring.ShouldBeEmpty();
    }

    [Fact]
    public void Changes_AreTheLastWeek_NewestFirst_WithTheirPageName()
    {
        var data = new InsightsData(
            [],
            [
                Change("VI-CV-2612-0001", Now.AddDays(-1), "vulnintel", "vulnerabilities"),
                Change("SW-OP-2612-0001", Now.AddHours(-2), "surfacewatch", "open-ports", isFixed: true),
                Change("AS-SD-2612-0001", Now.AddDays(-9), "assetscope", "subdomain-mapper"), // older than a week
                Change("BG-XX-2612-0001", Now.AddHours(-1), "brandguard", "social-presence"), // not subscribed
            ],
            [],
            []);

        var changes = InsightsBuilder.Build(All, data, Now).Changes;

        changes.Select(c => c.Reference).ShouldBe(["SW-OP-2612-0001", "VI-CV-2612-0001"]);
        changes[0].Fixed.ShouldBeTrue();
        changes[0].SubModuleName.ShouldBe("open-ports page");
    }

    [Fact]
    public void ExposedAssets_AreRankedByCriticalThenHigh_AndLinkToTheirWorstFinding()
    {
        var data = new InsightsData(
            [],
            [],
            [
                Open("a.bank.in", FindingSeverity.High, 2, "surfacewatch", "open-ports"),
                Open("a.bank.in", FindingSeverity.High, 2, "surfacewatch", "open-ports"),
                Open("b.bank.in", FindingSeverity.Critical, 1, "vulnintel", "vulnerabilities"),
                Open("b.bank.in", FindingSeverity.Low, 1, "assetscope", "subdomain-mapper"),
            ],
            []);

        var exposed = InsightsBuilder.Build(All, data, Now).ExposedAssets;

        exposed.Select(a => a.Asset).ShouldBe(["b.bank.in", "a.bank.in"]);
        exposed[0].Open.ShouldBe(new SeverityCountsDto(1, 0, 0, 1));
        (exposed[0].WorstModuleCode, exposed[0].WorstSubModuleCode).ShouldBe(("vulnintel", "vulnerabilities"));
    }

    [Fact]
    public void Age_CountsOpenFindingsPerBand_AndListsTheOldestSeriousOnes()
    {
        var data = new InsightsData(
            [],
            [],
            [
                Open("a.bank.in", FindingSeverity.Low, 2, "assetscope", "subdomain-mapper"),
                Open("a.bank.in", FindingSeverity.High, 12, "surfacewatch", "open-ports"),
                Open("b.bank.in", FindingSeverity.Critical, 40, "vulnintel", "vulnerabilities"),
                Open("c.bank.in", FindingSeverity.Medium, 200, "surfacewatch", "open-ports"),
            ],
            []);

        var insights = InsightsBuilder.Build(All, data, Now);

        insights.Age.Select(b => b.Count).ShouldBe([1, 1, 1, 1]);
        insights.Oldest.Select(o => o.DaysOpen).ShouldBe([40, 12]); // only Critical and High, oldest first
    }

    [Fact]
    public void ChangeDays_CountTheLastWeekPerIndiaDay_FoundBySeverityAndFixed()
    {
        var data = new InsightsData(
            [],
            [],
            [],
            [
                new("surfacewatch", FindingSeverity.High, false, Now.AddHours(-1)),
                new("surfacewatch", FindingSeverity.Critical, false, Now.AddHours(-2)),
                new("surfacewatch", FindingSeverity.Low, true, Now.AddHours(-3)),
                new("vulnintel", FindingSeverity.Low, false, Now.AddDays(-3)),
                new("brandguard", FindingSeverity.High, false, Now.AddHours(-1)), // not subscribed
            ]);

        var days = InsightsBuilder.Build(All, data, Now).ChangeDays;

        days.Count.ShouldBe(InsightsBuilder.ChangeDays);
        days[^1].Day.ShouldBe(new DateOnly(2026, 12, 12));
        days[^1].Found.ShouldBe(new SeverityCountsDto(1, 1, 0, 0));
        days[^1].Fixed.ShouldBe(1);
        days[^4].Found.Low.ShouldBe(1);
    }

    private static ModuleDto Module(string code, params string[] pages) =>
        new(code, code, null, code, code, "Active", 10, pages.Select(p => new SubModuleDto(p, $"{p} page", p, "Active", 10, [])).ToList());

    private static ChangeRow Change(string reference, DateTimeOffset at, string module, string sub, bool isFixed = false) =>
        new(Guid.NewGuid(), reference, "Title", FindingSeverity.High, isFixed, at, module, sub, "www.bank.in");

    private static OpenFindingRow Open(string asset, FindingSeverity severity, int daysOpen, string module, string sub) =>
        new(Guid.NewGuid(), "REF", "Title", severity, Now.AddDays(-daysOpen), module, sub, asset);
}
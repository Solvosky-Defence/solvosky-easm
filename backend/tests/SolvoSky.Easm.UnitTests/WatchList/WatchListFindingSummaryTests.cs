using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListFindingSummaryTests
{
    private static readonly WatchListModuleInfo[] Modules =
    [
        new("vulnintel", "Vulnerabilities", "vulnerabilities", "vulnintel", 50),
        new("mailshield", "Email Security", "email-security", "mailshield", 30),
        new("surfacewatch", "Surface Intelligence", "surface-intelligence", "surfacewatch", 20),
    ];

    [Fact]
    public void Build_CountsOpenBySeverityAndResolved_PerModule()
    {
        var rows = new[]
        {
            new WatchListFindingCountRow("vulnintel", true, FindingSeverity.Critical, 2),
            new WatchListFindingCountRow("vulnintel", true, FindingSeverity.Low, 5),
            new WatchListFindingCountRow("vulnintel", false, FindingSeverity.High, 4),
            new WatchListFindingCountRow("mailshield", true, FindingSeverity.Medium, 1),
            new WatchListFindingCountRow("surfacewatch", false, FindingSeverity.Low, 3),
        };

        var summary = WatchListFindingSummary.Build(rows, Modules);

        summary.Open.ShouldBe(new WatchListAlertCounts(2, 0, 1, 5));
        summary.Resolved.ShouldBe(7);
        summary.Modules.Select(m => m.Code).ShouldBe(new[] { "vulnintel", "mailshield", "surfacewatch" }); // riskiest open first, then most resolved
        var vuln = summary.Modules[0];
        vuln.ShouldSatisfyAllConditions(
            m => m.Name.ShouldBe("Vulnerabilities"),
            m => m.RouteKey.ShouldBe("vulnerabilities"),
            m => m.Open.ShouldBe(new WatchListAlertCounts(2, 0, 0, 5)),
            m => m.Resolved.ShouldBe(4));
        summary.Modules[2].Open.Total.ShouldBe(0); // only resolved findings, still listed
    }

    [Fact]
    public void Build_ListsAModuleMissingFromTheCatalogueUnderItsCode()
    {
        var summary = WatchListFindingSummary.Build([new WatchListFindingCountRow("legacy", true, FindingSeverity.Low, 1)], Modules);
        summary.Modules.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            m => m.Name.ShouldBe("legacy"),
            m => m.RouteKey.ShouldBeNull());
    }

    [Fact]
    public void Build_OfNothing_IsEmpty()
    {
        var summary = WatchListFindingSummary.Build([], Modules);
        summary.Open.ShouldBe(WatchListAlertCounts.None);
        summary.Resolved.ShouldBe(0);
        summary.Modules.ShouldBeEmpty();
    }
}
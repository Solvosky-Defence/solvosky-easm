using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Findings.Queue;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.Findings;

/// <summary>Findings page (SRS 5.6): risk, filters, row shaping, summary, export cells and assignment rules.</summary>
public sealed class FindingQueueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.NewGuid();

    private static readonly FindingQueueCatalog Catalog = new(
    [
        Module("assetscope", "AssetScope", ("subdomain-mapper", "Subdomain Mapper"), ("whois-watchguard", "WHOIS WatchGuard")),
        Module("surfacewatch", "SurfaceWatch", ("open-ports", "Open Ports")),
    ]);

    private static ModuleDto Module(string code, string name, params (string Code, string Name)[] subs) =>
        new(code, name, null, "radar", code, "live", 1, subs.Select((s, i) => new SubModuleDto(s.Code, s.Name, s.Code, "live", i, [])).ToList());

    private static FindingQueueRow Row(FindingSeverity severity = FindingSeverity.High, FindingStatus status = FindingStatus.Open, Guid? assignee = null) =>
        new(Guid.NewGuid(), "SW-OP-2612-0001", "surfacewatch", "open-ports", "RDP open", "tcp/3389", severity, status, "vpn.example.com",
            ["203.0.113.10"], Now.AddDays(-3), Now.AddHours(-2), assignee, assignee is null ? null : "Asha", 2)
        { Location = "Mumbai, India" };

    [Theory]
    [InlineData(FindingSeverity.Critical, 0.5, 100)]
    [InlineData(FindingSeverity.Critical, 3, 96)]
    [InlineData(FindingSeverity.High, 20, 73)]
    [InlineData(FindingSeverity.Medium, 60, 45)]
    [InlineData(FindingSeverity.Low, 0.1, 30)]
    public void Risk_IsSeverityPlusRecency(FindingSeverity severity, double daysAgo, int expected) =>
        FindingRisk.Score(severity, FindingStatus.Open, Now.AddDays(-daysAgo), Now).ShouldBe(expected);

    [Fact]
    public void Risk_OfAResolvedFinding_IsZero_AndRecencyNeverLiftsAboveTheNextSeverity()
    {
        FindingRisk.Score(FindingSeverity.Critical, FindingStatus.Fixed, Now, Now).ShouldBe(0);
        FindingRisk.Score(FindingSeverity.Low, FindingStatus.FalsePositive, Now, Now).ShouldBe(0);
        FindingRisk.Score(FindingSeverity.High, FindingStatus.Open, Now, Now)
            .ShouldBeLessThan(FindingRisk.Score(FindingSeverity.Critical, FindingStatus.Open, Now.AddYears(-1), Now));
        FindingRisk.Score(FindingSeverity.Medium, FindingStatus.Open, Now, Now)
            .ShouldBeLessThan(FindingRisk.Score(FindingSeverity.High, FindingStatus.Open, Now.AddYears(-1), Now));
    }

    [Fact]
    public void Filters_ResolveMe_None_AndDays_AndKeepToTheSubscription()
    {
        var mine = FindingQueueFilters.Build(new FindingQueueQuery { Assignee = "me", Days = 7, Search = "  open  " }, Catalog, Me, Now);
        mine.AssigneeId.ShouldBe(Me);
        mine.OnlyUnassigned.ShouldBeFalse();
        mine.SeenSince.ShouldBe(Now.AddDays(-7));
        mine.Search.ShouldBe("open");
        mine.SearchChecks.AsEnumerable().ShouldBe(["surfacewatch/open-ports"]);
        mine.Sort.ShouldBe(FindingQueueSort.Risk);
        mine.AllowedChecks.AsEnumerable().ShouldBe(["assetscope/subdomain-mapper", "assetscope/whois-watchguard", "surfacewatch/open-ports"], ignoreOrder: true);

        var nobody = FindingQueueFilters.Build(new FindingQueueQuery { Assignee = "none", Module = " AssetScope ", Sort = "newest" }, Catalog, Me, Now);
        nobody.OnlyUnassigned.ShouldBeTrue();
        nobody.AssigneeId.ShouldBeNull();
        nobody.Module.ShouldBe("assetscope");
        nobody.Sort.ShouldBe("newest");
        nobody.Search.ShouldBeNull();
        nobody.SearchChecks.ShouldBeEmpty();

        var someone = Guid.NewGuid();
        FindingQueueFilters.Build(new FindingQueueQuery { Assignee = someone.ToString() }, Catalog, Me, Now).AssigneeId.ShouldBe(someone);
        Should.Throw<BusinessRuleException>(() => FindingQueueFilters.Build(new FindingQueueQuery { Assignee = "everyone" }, Catalog, Me, Now));
    }

    [Fact]
    public void Catalog_FindsChecksByModuleOrSubModuleName()
    {
        Catalog.ChecksNamed("assetscope").Count.ShouldBe(2);
        Catalog.ChecksNamed("WHOIS").AsEnumerable().ShouldBe(["assetscope/whois-watchguard"]);
        Catalog.ChecksNamed("nothing").ShouldBeEmpty();
        Catalog.ModuleName("unknown").ShouldBe("unknown");
        Catalog.SubModuleName("surfacewatch", "open-ports").ShouldBe("Open Ports");
    }

    [Fact]
    public void Rows_AreShapedWithNamesRiskAndAssignee()
    {
        var row = Row(assignee: Me);

        var item = FindingQueueItems.Shape(row, Catalog, Now);

        item.ModuleName.ShouldBe("SurfaceWatch");
        item.SubModuleName.ShouldBe("Open Ports");
        item.Risk.ShouldBe(80);
        item.Asset.ShouldBe("vpn.example.com");
        item.Location.ShouldBe("Mumbai, India");
        item.AssigneeId.ShouldBe(Me);
        item.AssigneeName.ShouldBe("Asha");
        item.Comments.ShouldBe(2);
    }

    [Fact]
    public void Summary_CountsOpenFindingsPerSeverityAndModule()
    {
        var summary = FindingQueueItems.Summary(
            Catalog,
            [
                new("surfacewatch", "open-ports", FindingSeverity.Critical, 2),
                new("surfacewatch", "open-ports", FindingSeverity.Low, 5),
                new("assetscope", "whois-watchguard", FindingSeverity.High, 1),
            ],
            mine: 3,
            nobody: 4);

        summary.Open.ShouldBe(new FindingQueueSeverityCounts(2, 1, 0, 5, 8));
        summary.AssignedToMe.ShouldBe(3);
        summary.Unassigned.ShouldBe(4);
        summary.Modules.Select(m => (m.Code, m.Open)).ShouldBe([("assetscope", 1), ("surfacewatch", 7)]);
        summary.Modules[0].SubModules.Select(s => s.Name).ShouldBe(["Subdomain Mapper", "WHOIS WatchGuard"]);
    }

    [Fact]
    public void Export_CellsAreReadable_AndDetailsDescribeTheFilters()
    {
        var item = FindingQueueItems.Shape(Row(), Catalog, Now);

        var cells = ExportFindingQueueHandler.Cells(item);

        cells.Count.ShouldBe(ExportFindingQueueHandler.Headers.Length);
        cells[1].ShouldBe("RDP open – tcp/3389");
        cells[2].ShouldBe("SurfaceWatch / Open Ports");
        cells[4].ShouldBe("80");
        cells[8].ShouldBe("Open");
        cells[9].ShouldBe("Unassigned");
        ExportFindingQueueHandler.Cells(FindingQueueItems.Shape(Row(status: FindingStatus.Fixed), Catalog, Now))[4].ShouldBe("–");

        var details = ExportFindingQueueHandler.Details(
            new FindingQueueQuery { Module = "surfacewatch", Severity = FindingSeverity.High, Assignee = "me", Days = 1, Search = "rdp" },
            Catalog,
            12);
        details[0].ShouldBe("SurfaceWatch · High · Assigned to me · Seen in the last 24 hours · Search: rdp");
        details[1].ShouldBe("12 rows");
        ExportFindingQueueHandler.Details(new FindingQueueQuery(), Catalog, ReportExporter.MaxRows)[0].ShouldBe("All findings");
    }

    [Theory]
    [InlineData("assignee=me", true)]
    [InlineData("assignee=none", true)]
    [InlineData("assignee=someone", false)]
    [InlineData("days=7", true)]
    [InlineData("days=5", false)]
    [InlineData("sort=risk", true)]
    [InlineData("sort=fingerprint", false)]
    [InlineData("module=surfacewatch", true)]
    [InlineData("module=Surface Watch", false)]
    public void Query_IsValidated(string parameter, bool valid)
    {
        var (key, value) = (parameter.Split('=')[0], parameter.Split('=')[1]);
        var query = key switch
        {
            "assignee" => new FindingQueueQuery { Assignee = value },
            "days" => new FindingQueueQuery { Days = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) },
            "sort" => new FindingQueueQuery { Sort = value },
            _ => new FindingQueueQuery { Module = value },
        };

        new FindingQueueQueryValidator().Validate(query).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void Assign_SetsAndClearsTheAssignee_AndRefusesAnEmptyId()
    {
        var finding = Finding.Open(Guid.NewGuid(), "AS-SD-2612-0001", "assetscope", "subdomain-mapper", "subdomain", Guid.NewGuid(),
            new string('a', Finding.FingerprintLength), "shop.example.com", null, FindingSeverity.Medium, Now);

        finding.Assign(Me, Now).ShouldBeTrue();
        finding.AssigneeId.ShouldBe(Me);
        finding.AssignedAt.ShouldBe(Now);
        finding.Assign(Me, Now.AddHours(1)).ShouldBeFalse();
        finding.AssignedAt.ShouldBe(Now);

        finding.Assign(null, Now.AddHours(2)).ShouldBeTrue();
        finding.AssigneeId.ShouldBeNull();
        finding.AssignedAt.ShouldBeNull();
        Should.Throw<ArgumentException>(() => finding.Assign(Guid.Empty, Now));

        new AssignFindingRequestValidator().Validate(new AssignFindingRequest(Guid.Empty)).IsValid.ShouldBeFalse();
        new AssignFindingRequestValidator().Validate(new AssignFindingRequest(null)).IsValid.ShouldBeTrue();
    }
}
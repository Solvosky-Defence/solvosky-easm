using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Audit;

namespace SolvoSky.Easm.UnitTests.Workspace;

/// <summary>Users → Activity: filters, validation, page views and the IP address kept with audit rows.</summary>
public sealed class TeamActivityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 5, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData(" ::ffff:198.51.100.4 ", "198.51.100.4")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("unknown", null)]
    [InlineData("<script>", null)]
    [InlineData("", null)]
    public void IpAddresses_AreStoredCanonical_AndAnythingElseIsDropped(string input, string? expected)
    {
        AuditEntry.NormalizeIp(input).ShouldBe(expected);
        AuditEntry.Record(Now, null, null, "user.updated", "x", ipAddress: input).IpAddress.ShouldBe(expected);
    }

    [Fact]
    public void Dates_AreIndiaDays_SentToTheDatabaseInUtc()
    {
        var filter = TeamActivityFilters.Build(new TeamActivityQuery
        {
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 1),
            Actor = [Guid.Parse("11111111-1111-1111-1111-111111111111"), Guid.Parse("11111111-1111-1111-1111-111111111111")],
            Search = "  rdp ",
        });

        filter.FromUtc.ShouldBe(new DateTimeOffset(2026, 11, 30, 18, 30, 0, TimeSpan.Zero));
        filter.ToUtcExclusive.ShouldBe(new DateTimeOffset(2026, 12, 1, 18, 30, 0, TimeSpan.Zero));
        filter.FromUtc!.Value.Offset.ShouldBe(TimeSpan.Zero);
        filter.Actors.Count.ShouldBe(1);
        filter.Search.ShouldBe("rdp");
        TeamActivityFilters.Build(new TeamActivityQuery { Search = "   " }).Search.ShouldBeNull();
    }

    [Theory]
    [InlineData("finding.status-changed", "finding")]
    [InlineData("auth.signed-in", "auth")]
    [InlineData("page.viewed", "page")]
    [InlineData("odd", "odd")]
    public void Category_IsThePartBeforeTheDot(string action, string category) =>
        TeamActivityVocabulary.CategoryOf(action).ShouldBe(category);

    [Fact]
    public void Query_AcceptsKnownValuesOnly()
    {
        var validator = new TeamActivityQueryValidator();
        validator.Validate(new TeamActivityQuery { Category = "finding", Resource = "user" }).IsValid.ShouldBeTrue();
        validator.Validate(new TeamActivityQuery { Category = "billing" }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { Resource = "subscription" }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { Sort = "actor" }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { From = new DateOnly(2026, 12, 2), To = new DateOnly(2026, 12, 1) }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { From = new DateOnly(2025, 1, 1), To = new DateOnly(2026, 12, 1) }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { Actor = Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray() }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { Actor = [Guid.Empty] }).IsValid.ShouldBeFalse();
        validator.Validate(new TeamActivityQuery { Scope = "admins" }).IsValid.ShouldBeTrue();
        validator.Validate(new TeamActivityQuery { Category = "ui" }).IsValid.ShouldBeTrue();
        validator.Validate(new TeamActivityQuery { Scope = "users" }).IsValid.ShouldBeTrue();
        validator.Validate(new TeamActivityQuery { Scope = "everyone" }).IsValid.ShouldBeFalse();
        TeamActivityFilters.Build(new TeamActivityQuery { Scope = "users" }).Scope.ShouldBe("users");
    }

    [Theory]
    [InlineData("/app", true)]
    [InlineData("/app/findings", true)]
    [InlineData("/app/ops/watch-list/0195f1a2-7c1e-7000-8000-000000000001", true)]
    [InlineData("/app/findings?severity=High", false)]
    [InlineData("/admin/organizations", false)]
    [InlineData("https://evil.example/app", false)]
    [InlineData("/app/../admin", false)]
    [InlineData("/app/a/b/c/d/e/f/g", false)]
    public void PageViews_AcceptWorkspacePathsOnly(string path, bool valid) =>
        new PageViewRequestValidator().Validate(new PageViewRequest(path, "Page")).IsValid.ShouldBe(valid);

    [Fact]
    public void PageView_KeepsPlainTextAndRefusesBadInput()
    {
        var organization = Guid.NewGuid();
        var user = Guid.NewGuid();

        var view = UiEvent.PageView(organization, user, " /app/findings ", "Find\u0007ings", "::ffff:203.0.113.9", Now);

        view.Path.ShouldBe("/app/findings");
        view.Title.ShouldBe("Findings");
        view.IpAddress.ShouldBe("203.0.113.9");
        view.OccurredAt.ShouldBe(Now);
        view.Kind.ShouldBe(UiEventKind.PageView);
        view.Label.ShouldBeNull();
        Should.Throw<ArgumentException>(() => UiEvent.PageView(Guid.Empty, user, "/app", "Dashboard", null, Now));
        Should.Throw<ArgumentException>(() => UiEvent.PageView(organization, user, "/app", new string('x', 101), null, Now));

        var click = UiEvent.Click(organization, user, "/app/findings", "Findings", " Export\tCSV ", null, Now);
        click.Kind.ShouldBe(UiEventKind.Click);
        click.Label.ShouldBe("ExportCSV");
        Should.Throw<ArgumentException>(() => UiEvent.Click(organization, user, "/app", "Dashboard", "  ", null, Now));
        Should.Throw<ArgumentException>(() => UiEvent.Click(organization, user, "/app", "Dashboard", new string('x', 101), null, Now));
        new PageViewRequestValidator().Validate(new PageViewRequest("/app", "Find\u0007ings")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Clicks_ComeInSmallBatches_FromWorkspacePages_WithVisibleLabelsOnly()
    {
        var validator = new ClickBatchRequestValidator();
        static ClickEvent Click(string path = "/app/findings", string label = "Export CSV") => new(path, "Findings", label);

        validator.Validate(new ClickBatchRequest([Click(), Click(label: "Assigned to me")])).IsValid.ShouldBeTrue();
        validator.Validate(new ClickBatchRequest([])).IsValid.ShouldBeFalse();
        validator.Validate(new ClickBatchRequest(Enumerable.Range(0, 26).Select(_ => Click()).ToList())).IsValid.ShouldBeFalse();
        validator.Validate(new ClickBatchRequest([Click(path: "/admin/users")])).IsValid.ShouldBeFalse();
        validator.Validate(new ClickBatchRequest([Click(label: "")])).IsValid.ShouldBeFalse();
        validator.Validate(new ClickBatchRequest([Click(label: new string('x', 101))])).IsValid.ShouldBeFalse();
        validator.Validate(new ClickBatchRequest([Click(label: "line\nbreak")])).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Export_RowsAreReadable()
    {
        var row = new TeamActivityDto(Guid.NewGuid(), Now, "finding.assigned", "finding", "Finding AS-1 assigned to Asha", Guid.NewGuid(),
            "Ravi", "Org Admin", "finding", "203.0.113.9");

        var cells = ExportTeamActivityHandler.Cells(row);

        cells.Count.ShouldBe(ExportTeamActivityHandler.Headers.Length);
        cells[0].ShouldBe("17 Dec 2026, 10:30 AM IST");
        cells[1].ShouldBe("Ravi");
        cells[5].ShouldBe("Finding AS-1 assigned to Asha");
        cells[6].ShouldBe("203.0.113.9");
        ExportTeamActivityHandler.Cells(row with { IpAddress = null })[6].ShouldBeEmpty();
    }
}
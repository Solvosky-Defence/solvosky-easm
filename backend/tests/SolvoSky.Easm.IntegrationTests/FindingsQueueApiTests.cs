using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Findings page (SRS 5.6) against real PostgreSQL: one queue over the subscribed modules, search, filters, sort,
/// export, assignment (history and audit log) and tenant isolation. Results are seeded directly (fake scanner output).
/// </summary>
public sealed class FindingsQueueApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Queue = "/api/v1/findings";
    private static readonly string[] AssetScope = ["assetscope"];

    private sealed record Seeded(Guid CriticalId, Guid MediumId, string Subdomain);

    /// <summary>A Critical WHOIS finding seen now and a Medium subdomain finding seen 10 days ago.</summary>
    private Task<Seeded> SeedAsync(TestOrganization tenant) => factory.WithDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var name = $"vpn.{tenant.Domain}";
        var subdomain = Asset.Discover(tenant.Id, AssetKind.Subdomain, name, tenant.Domain, null, baseline: true, now);
        subdomain.ObserveResolved(["crtsh"], ["203.0.113.20"], [], false, false, false, now);
        var medium = Finding.Open(tenant.Id, Reference("AS-SD"), "assetscope", "subdomain-mapper", "subdomain", subdomain.Id,
            Fingerprint(name), name, "No HTTPS redirect", FindingSeverity.Medium, now.AddDays(-10));

        var domain = Asset.Discover(tenant.Id, AssetKind.Domain, tenant.Domain, tenant.Domain, null, baseline: true, now);
        var critical = Finding.Open(tenant.Id, Reference("AS-WH"), "assetscope", "whois-watchguard", "domain-registration", domain.Id,
            Fingerprint(tenant.Domain), tenant.Domain, "Expires in 5 day(s)", FindingSeverity.Critical, now);

        db.AddRange(subdomain, domain, medium, critical);
        await db.SaveChangesAsync();
        return new Seeded(critical.Id, medium.Id, name);
    });

    private static string Reference(string prefix) => $"{prefix}-Q-{Guid.NewGuid():N}"[..24];

    private static string Fingerprint(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value + Guid.NewGuid())));

    [Fact]
    public async Task Queue_ListsTheOwnOrganisation_RiskFirst_AndSearchCannotReachOthers()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seededA = await SeedAsync(a);
        var seededB = await SeedAsync(b);
        using var adminA = Client(app, a.AdminToken);

        var list = await JsonAsync(await adminA.GetAsync(Queue));
        list.GetProperty("totalCount").GetInt64().ShouldBe(2);
        var first = list.GetProperty("items")[0];
        first.GetProperty("id").GetGuid().ShouldBe(seededA.CriticalId);
        first.GetProperty("risk").GetInt32().ShouldBe(100);
        first.GetProperty("moduleCode").GetString().ShouldBe("assetscope");
        first.GetProperty("subModuleName").GetString().ShouldNotBeNullOrWhiteSpace();
        list.GetProperty("items")[1].GetProperty("asset").GetString().ShouldBe(seededA.Subdomain);

        (await JsonAsync(await adminA.GetAsync($"{Queue}?search={seededB.Subdomain[..20]}"))).GetProperty("totalCount").GetInt64().ShouldBe(0);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?search=203.0.113.20"))).GetProperty("totalCount").GetInt64().ShouldBe(1);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?severity=Medium"))).GetProperty("totalCount").GetInt64().ShouldBe(1);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?days=7"))).GetProperty("totalCount").GetInt64().ShouldBe(1);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?sort=newest"))).GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(seededA.CriticalId);

        var summary = await JsonAsync(await adminA.GetAsync($"{Queue}/summary"));
        summary.GetProperty("open").GetProperty("critical").GetInt32().ShouldBe(1);
        summary.GetProperty("open").GetProperty("total").GetInt32().ShouldBe(2);
        summary.GetProperty("unassigned").GetInt32().ShouldBe(2);

        using var anonymous = Client(app);
        (await anonymous.GetAsync(Queue)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Queue_ShowsOnlySubscribedModules()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["surfacewatch"]);
        await SeedAsync(tenant);
        using var orgAdmin = Client(app, tenant.AdminToken);

        (await JsonAsync(await orgAdmin.GetAsync(Queue))).GetProperty("totalCount").GetInt64().ShouldBe(0);
        (await JsonAsync(await orgAdmin.GetAsync($"{Queue}?module=assetscope"))).GetProperty("totalCount").GetInt64().ShouldBe(0);
        (await JsonAsync(await orgAdmin.GetAsync($"{Queue}/summary"))).GetProperty("open").GetProperty("total").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task Assignment_IsRecorded_FiltersWork_AndStaysInsideTheOrganisation()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seededA = await SeedAsync(a);
        var seededB = await SeedAsync(b);
        using var adminA = Client(app, a.AdminToken);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, a.Id));
        using var adminB = Client(app, b.AdminToken);

        var people = await JsonAsync(await adminA.GetAsync($"{Queue}/assignees"));
        people.GetArrayLength().ShouldBe(2);
        var analystId = people.EnumerateArray().Single(p => p.GetProperty("role").GetString() == "Analyst").GetProperty("id").GetGuid();
        var adminBId = (await JsonAsync(await adminB.GetAsync($"{Queue}/assignees")))[0].GetProperty("id").GetGuid();

        (await adminA.PutAsJsonAsync($"{Queue}/{seededA.MediumId}/assignee", new { assigneeId = analystId })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await JsonAsync(await analyst.GetAsync($"{Queue}?assignee=me"))).GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(seededA.MediumId);
        (await JsonAsync(await analyst.GetAsync($"{Queue}/summary"))).GetProperty("assignedToMe").GetInt32().ShouldBe(1);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?assignee={analystId}"))).GetProperty("totalCount").GetInt64().ShouldBe(1);
        var unassigned = await JsonAsync(await adminA.GetAsync($"{Queue}?assignee=none"));
        unassigned.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(seededA.CriticalId);

        var events = await JsonAsync(await adminA.GetAsync($"{Queue}/{seededA.MediumId}/events"));
        var assigned = events.EnumerateArray().Single(e => e.GetProperty("kind").GetString() == "Assigned");
        assigned.GetProperty("text").GetString().ShouldBe("Assigned to Analyst");
        var audited = await factory.WithDbAsync(db => db.AuditEntries.CountAsync(e => e.Action == "finding.assigned" && e.TargetId == seededA.MediumId));
        audited.ShouldBe(1);

        // Another organisation's finding is not found; another organisation's person cannot be chosen.
        (await adminA.PutAsJsonAsync($"{Queue}/{seededB.MediumId}/assignee", new { assigneeId = analystId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.PutAsJsonAsync($"{Queue}/{seededA.CriticalId}/assignee", new { assigneeId = adminBId })).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await adminA.PutAsJsonAsync($"{Queue}/{seededA.CriticalId}/assignee", new { assigneeId = Guid.Empty })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(await adminB.GetAsync($"{Queue}?assignee={analystId}"))).GetProperty("totalCount").GetInt64().ShouldBe(0);

        (await adminA.PutAsJsonAsync($"{Queue}/{seededA.MediumId}/assignee", new { assigneeId = (Guid?)null })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await JsonAsync(await adminA.GetAsync($"{Queue}?assignee=none"))).GetProperty("totalCount").GetInt64().ShouldBe(2);
    }

    [Fact]
    public async Task Queue_RejectsInvalidQueries_AndExportsCsvAndPdf()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seeded = await SeedAsync(tenant);
        using var orgAdmin = Client(app, tenant.AdminToken);

        foreach (var bad in new[] { "pageSize=101", "sort=fingerprint", "days=5", "assignee=everyone", "status=Nope", "module=Not A Code" })
        {
            (await orgAdmin.GetAsync($"{Queue}?{bad}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest, bad);
        }

        using var csv = await orgAdmin.GetAsync($"{Queue}/export?format=Csv&severity=Critical");
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        csv.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        var text = await csv.Content.ReadAsStringAsync();
        text.ShouldContain("Alert ID");
        text.ShouldContain(tenant.Domain);
        text.ShouldNotContain(seeded.Subdomain);

        using var pdf = await orgAdmin.GetAsync($"{Queue}/export?format=Pdf");
        pdf.StatusCode.ShouldBe(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
    }
}
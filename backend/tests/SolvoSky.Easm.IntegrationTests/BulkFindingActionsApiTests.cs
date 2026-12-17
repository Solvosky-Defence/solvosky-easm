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
/// Bulk actions on ticked table rows against real PostgreSQL: one status for many findings (all or nothing, same
/// history and audit as a single change) and exports of the selection only – on the module pages (CSV) and the
/// Findings page (CSV / PDF). Results are seeded directly (fake scanner output).
/// </summary>
public sealed class BulkFindingActionsApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string BulkStatus = "/api/v1/findings/bulk-status";
    private const string ModuleExport = "/api/v1/modules/assetscope/subdomain-mapper/export";
    private static readonly string[] AssetScope = ["assetscope"];

    /// <summary>Three subdomain findings of one organisation; returns their IDs and host names.</summary>
    private Task<(Guid Id, string Name)[]> SeedAsync(TestOrganization tenant) => factory.WithDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var seeded = new List<(Guid, string)>();
        foreach (var label in new[] { "shop", "mail", "vpn" })
        {
            var name = $"{label}.{tenant.Domain}";
            var asset = Asset.Discover(tenant.Id, AssetKind.Subdomain, name, tenant.Domain, null, baseline: true, now);
            asset.ObserveResolved(["crtsh"], ["203.0.113.30"], [], false, false, false, now);
            var finding = Finding.Open(tenant.Id, Reference(), "assetscope", "subdomain-mapper", "subdomain", asset.Id,
                Fingerprint(name), name, "Seeded", FindingSeverity.Medium, now);
            db.AddRange(asset, finding);
            seeded.Add((finding.Id, name));
        }

        await db.SaveChangesAsync();
        return seeded.ToArray();
    });

    private static string Reference() => $"AS-SD-B-{Guid.NewGuid():N}"[..24];

    private static string Fingerprint(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value + Guid.NewGuid())));

    [Fact]
    public async Task BulkStatus_ChangesEveryTickedFinding_WithHistoryAndAudit()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var rows = await SeedAsync(tenant);
        using var orgAdmin = Client(app, tenant.AdminToken);
        var ticked = new[] { rows[0].Id, rows[1].Id };

        var result = await JsonAsync(await orgAdmin.PostAsJsonAsync(BulkStatus, new { ids = ticked, status = "FalsePositive" }));
        result.GetProperty("changed").GetInt32().ShouldBe(2);
        result.GetProperty("unchanged").GetInt32().ShouldBe(0);

        var again = await JsonAsync(await orgAdmin.PostAsJsonAsync(BulkStatus, new { ids = ticked, status = "FalsePositive" }));
        again.GetProperty("changed").GetInt32().ShouldBe(0);
        again.GetProperty("unchanged").GetInt32().ShouldBe(2);

        await factory.WithDbAsync(async db =>
        {
            var statuses = await db.Findings.IgnoreQueryFilters().Where(f => f.OrganizationId == tenant.Id)
                .ToDictionaryAsync(f => f.Id, f => f.Status);
            statuses[rows[0].Id].ShouldBe(FindingStatus.FalsePositive);
            statuses[rows[1].Id].ShouldBe(FindingStatus.FalsePositive);
            statuses[rows[2].Id].ShouldBe(FindingStatus.Open);
            (await db.FindingEvents.IgnoreQueryFilters().CountAsync(e => ticked.Contains(e.FindingId) && e.Kind == FindingEventKind.StatusChanged))
                .ShouldBe(2);
            (await db.AuditEntries.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == tenant.Id && e.Action == "finding.status-changed"))
                .ShouldBe(2);
            return true;
        });
    }

    [Fact]
    public async Task BulkStatus_IsAllOrNothing_AndCannotReachOtherOrganisations()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var rowsA = await SeedAsync(a);
        var rowsB = await SeedAsync(b);
        using var adminA = Client(app, a.AdminToken);

        using var mixed = await adminA.PostAsJsonAsync(BulkStatus, new { ids = new[] { rowsA[0].Id, rowsB[0].Id }, status = "Fixed" });
        mixed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.PostAsJsonAsync(BulkStatus, new { ids = new[] { Guid.NewGuid() }, status = "Fixed" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await factory.WithDbAsync(async db =>
        {
            (await db.Findings.IgnoreQueryFilters().CountAsync(f => f.Status != FindingStatus.Open && (f.Id == rowsA[0].Id || f.Id == rowsB[0].Id)))
                .ShouldBe(0);
            return true;
        });

        using var anonymous = Client(app);
        (await anonymous.PostAsJsonAsync(BulkStatus, new { ids = new[] { rowsA[0].Id }, status = "Fixed" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BulkStatus_RejectsInvalidSelections()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var rows = await SeedAsync(tenant);
        using var orgAdmin = Client(app, tenant.AdminToken);

        object[] invalid =
        [
            new { ids = Array.Empty<Guid>(), status = "Fixed" },
            new { ids = new[] { rows[0].Id, rows[0].Id }, status = "Fixed" },
            new { ids = new[] { Guid.Empty }, status = "Fixed" },
            new { ids = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToArray(), status = "Fixed" },
            new { ids = new[] { rows[0].Id }, status = "Gone" },
        ];
        foreach (var body in invalid)
        {
            (await orgAdmin.PostAsJsonAsync(BulkStatus, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task ExportOfTheSelection_ContainsOnlyTheTickedRows()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var rows = await SeedAsync(a);
        var other = await SeedAsync(b);
        using var orgAdmin = Client(app, a.AdminToken);

        using var moduleCsv = await orgAdmin.PostAsJsonAsync(ModuleExport, new { ids = new[] { rows[1].Id, other[0].Id } });
        moduleCsv.StatusCode.ShouldBe(HttpStatusCode.OK);
        moduleCsv.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        var csv = await moduleCsv.Content.ReadAsStringAsync();
        csv.ShouldContain(rows[1].Name);
        csv.ShouldNotContain(rows[0].Name);
        csv.ShouldNotContain(other[0].Name); // another organisation's ID is simply not exported

        using var queueCsv = await orgAdmin.PostAsJsonAsync("/api/v1/findings/export", new { ids = new[] { rows[2].Id } });
        queueCsv.StatusCode.ShouldBe(HttpStatusCode.OK);
        var queueText = await queueCsv.Content.ReadAsStringAsync();
        queueText.ShouldContain(rows[2].Name);
        queueText.ShouldNotContain(rows[0].Name);

        using var queuePdf = await orgAdmin.PostAsJsonAsync("/api/v1/findings/export", new { ids = new[] { rows[2].Id }, format = "Pdf" });
        queuePdf.StatusCode.ShouldBe(HttpStatusCode.OK);
        queuePdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");

        (await orgAdmin.PostAsJsonAsync(ModuleExport, new { ids = Array.Empty<Guid>() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await factory.WithDbAsync(async db =>
        {
            (await db.AuditEntries.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == a.Id && e.Summary.Contains("selected rows")))
                .ShouldBe(3);
            return true;
        });
    }
}
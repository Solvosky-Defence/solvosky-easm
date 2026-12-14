using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// AssetScope against real PostgreSQL (plan "Backend API endpoints"): findings tables, summary, detail, triage,
/// comments, CSV export, automatic verification and first scans, the CPanel scan controls and tenant isolation.
/// Results are seeded directly (fake scanner output); no Worker runs here, so queued scans stay queued.
/// </summary>
public sealed class AssetScopeApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Findings = "/api/v1/modules/assetscope/subdomain-mapper/findings";
    private const string WhoisFindings = "/api/v1/modules/assetscope/whois-watchguard/findings";
    private static readonly string[] AssetScope = ["assetscope"];

    private sealed record Seeded(Guid SubdomainFindingId, Guid WhoisFindingId, string Subdomain);

    /// <summary>One subdomain finding (Medium, a formula in its note) and one WHOIS finding (expires in 10 days).</summary>
    private Task<Seeded> SeedAsync(TestOrganization tenant) => factory.WithDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var name = $"shop.{tenant.Domain}";

        var subdomain = Asset.Discover(tenant.Id, AssetKind.Subdomain, name, tenant.Domain, null, baseline: true, now);
        subdomain.ObserveResolved(["crtsh"], ["203.0.113.10"], [], false, false, false, now);
        subdomain.RecordProbe(200, null, false, "Shop", "nginx", null, now);
        var subFinding = Finding.Open(tenant.Id, Reference("AS-SD"), "assetscope", "subdomain-mapper", "subdomain", subdomain.Id,
            Fingerprint(name), name, "=cmd|' /C calc'!A0", FindingSeverity.Medium, now);

        var domain = Asset.Discover(tenant.Id, AssetKind.Domain, tenant.Domain, tenant.Domain, null, baseline: true, now);
        var whois = WhoisRecord.Create(tenant.Id, domain.Id, tenant.Domain);
        whois.Apply(new WhoisSnapshot(WhoisSource.Rdap, "rdap.example", "Example Registrar", "9999", now.AddYears(-2), now.AddDays(-3),
            now.AddDays(10), ["clientTransferProhibited"], ["ns1.example.net"], false, true), now);
        var whoisFinding = Finding.Open(tenant.Id, Reference("AS-WH"), "assetscope", "whois-watchguard", "domain-registration", domain.Id,
            Fingerprint(tenant.Domain), tenant.Domain, "Expires in 10 day(s)", FindingSeverity.Critical, now);

        db.AddRange(subdomain, domain, whois, subFinding, whoisFinding);
        db.FindingEvents.Add(FindingEvent.For(subFinding, FindingEventKind.Created, null, null, "Medium", subFinding.Note));
        await db.SaveChangesAsync();
        return new Seeded(subFinding.Id, whoisFinding.Id, name);
    });

    private static string Reference(string prefix) => $"{prefix}-T-{Guid.NewGuid():N}"[..24];

    private static string Fingerprint(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value + Guid.NewGuid())));

    [Fact]
    public async Task Findings_ShowOnlyTheOwnOrganisation_AndOthersAreNotFound()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seededA = await SeedAsync(a);
        var seededB = await SeedAsync(b);
        using var adminA = Client(app, a.AdminToken);

        var list = await JsonAsync(await adminA.GetAsync(Findings));
        list.GetProperty("totalCount").GetInt64().ShouldBe(1);
        var row = list.GetProperty("items")[0];
        row.GetProperty("findingId").GetGuid().ShouldBe(seededA.SubdomainFindingId);
        row.GetProperty("status").GetString().ShouldBe("Open");
        row.GetProperty("comments").GetInt32().ShouldBe(0);
        var data = row.GetProperty("data");
        data.GetProperty("subdomain").GetString().ShouldBe(seededA.Subdomain);
        data.GetProperty("ip").GetString().ShouldBe("203.0.113.10");
        data.GetProperty("state").GetString().ShouldBe("Active");

        // B's finding by ID, and every action on it, from organisation A: 404 like an unknown ID.
        foreach (var path in new[] { $"/api/v1/findings/{seededB.SubdomainFindingId}", $"/api/v1/findings/{seededB.SubdomainFindingId}/events", $"/api/v1/findings/{Guid.NewGuid()}" })
        {
            (await adminA.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }

        (await adminA.PostAsJsonAsync($"/api/v1/findings/{seededB.SubdomainFindingId}/status", new { status = "FalsePositive" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.PostAsJsonAsync($"/api/v1/findings/{seededB.SubdomainFindingId}/comments", new { text = "mine now" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Search cannot reach B, and a header naming B changes nothing.
        (await JsonAsync(await adminA.GetAsync($"{Findings}?search={seededB.Subdomain[..15]}"))).GetProperty("totalCount").GetInt64().ShouldBe(0);
        using var spoof = new HttpRequestMessage(HttpMethod.Get, Findings);
        spoof.Headers.Add("X-Organization-Id", b.Id.ToString());
        (await JsonAsync(await adminA.SendAsync(spoof))).GetProperty("items")[0].GetProperty("findingId").GetGuid().ShouldBe(seededA.SubdomainFindingId);
    }

    [Fact]
    public async Task Findings_OfModulesOutsideThePlan_AreForbidden()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["surfacewatch"]);
        using var orgAdmin = Client(app, tenant.AdminToken);

        using var disabled = await orgAdmin.GetAsync(Findings);
        disabled.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await JsonAsync(disabled)).GetProperty("code").GetString().ShouldBe("module_disabled");
        (await orgAdmin.GetAsync("/api/v1/modules/surfacewatch/no-such-page/findings")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await orgAdmin.GetAsync("/api/v1/modules/surfacewatch/open-ports/findings")).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var anonymous = Client(app);
        (await anonymous.GetAsync(Findings)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Findings_RejectInvalidQueries()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        using var orgAdmin = Client(app, tenant.AdminToken);

        (await orgAdmin.GetAsync($"{Findings}?pageSize=101")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"{Findings}?status=Nope")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"{Findings}?sort=fingerprint")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"{Findings}?sort=-severity,detected")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Triage_And_Comments_AreRecordedInTheHistory()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seeded = await SeedAsync(tenant);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));

        (await analyst.PostAsJsonAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/status", new { status = "AcceptedRisk", comment = "Shop is behind a WAF" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var comment = await analyst.PostAsJsonAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/comments", new { text = "<script>alert(1)</script> reviewed" });
        comment.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await analyst.PostAsJsonAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/comments", new { text = new string('x', 2001) })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await analyst.PostAsJsonAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/comments", new { text = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await analyst.PostAsJsonAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/status", new { status = "Gone" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var events = (await JsonAsync(await analyst.GetAsync($"/api/v1/findings/{seeded.SubdomainFindingId}/events"))).EnumerateArray().ToList();
        events[0].GetProperty("kind").GetString().ShouldBe("Created");
        events[0].TryGetProperty("actorName", out _).ShouldBeFalse(); // the scanner, not a person
        events.Skip(1).Select(e => e.GetProperty("kind").GetString()).Order(StringComparer.Ordinal).ShouldBe(new[] { "Comment", "Comment", "StatusChanged" });
        var statusChange = events.Single(e => e.GetProperty("kind").GetString() == "StatusChanged");
        statusChange.GetProperty("from").GetString().ShouldBe("Open");
        statusChange.GetProperty("to").GetString().ShouldBe("Accept Risk");
        statusChange.GetProperty("actorName").GetString().ShouldBe("Analyst");
        events.Select(e => e.TryGetProperty("text", out var text) ? text.GetString() : null)
            .ShouldContain("<script>alert(1)</script> reviewed"); // stored and returned as text

        var accepted = await JsonAsync(await analyst.GetAsync($"{Findings}?status=AcceptedRisk"));
        accepted.GetProperty("totalCount").GetInt64().ShouldBe(1);
        accepted.GetProperty("items")[0].GetProperty("comments").GetInt32().ShouldBe(2);
        (await JsonAsync(await analyst.GetAsync($"{Findings}?status=Open"))).GetProperty("totalCount").GetInt64().ShouldBe(0);

        // History is append-only in the database too.
        var update = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.WithDbAsync(db =>
            db.Database.ExecuteSqlRawAsync("UPDATE results.finding_events SET text = 'changed'")));
        update.SqlState.ShouldBe("42501");
    }

    [Fact]
    public async Task Summary_Detail_AndExport()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seeded = await SeedAsync(tenant);
        using var orgAdmin = Client(app, tenant.AdminToken);

        var summary = await JsonAsync(await orgAdmin.GetAsync("/api/v1/modules/assetscope/subdomain-mapper/summary"));
        summary.GetProperty("total").GetInt64().ShouldBe(1);
        var groups = summary.GetProperty("groups");
        groups.GetProperty("state")[0].GetProperty("name").GetString().ShouldBe("Active");
        groups.GetProperty("severity")[0].GetProperty("name").GetString().ShouldBe("medium");
        groups.GetProperty("detected").GetArrayLength().ShouldBe(1);

        var whoisSummary = await JsonAsync(await orgAdmin.GetAsync("/api/v1/modules/assetscope/whois-watchguard/summary"));
        whoisSummary.GetProperty("groups").GetProperty("expiryBand")[0].GetProperty("name").GetString().ShouldBe("Critical (<30d)");
        whoisSummary.GetProperty("groups").GetProperty("privacy")[0].GetProperty("name").GetString().ShouldBe("Disabled");

        var whoisRows = await JsonAsync(await orgAdmin.GetAsync($"{WhoisFindings}?expiryBand=Critical"));
        whoisRows.GetProperty("totalCount").GetInt64().ShouldBe(1);
        whoisRows.GetProperty("items")[0].GetProperty("data").GetProperty("remainingDays").GetInt32().ShouldBeInRange(9, 10);
        (await JsonAsync(await orgAdmin.GetAsync($"{WhoisFindings}?expiryBand=Healthy"))).GetProperty("totalCount").GetInt64().ShouldBe(0);

        var detail = await JsonAsync(await orgAdmin.GetAsync($"/api/v1/findings/{seeded.WhoisFindingId}"));
        detail.GetProperty("whois").GetProperty("registrar").GetString().ShouldBe("Example Registrar");
        detail.GetProperty("whois").GetProperty("hasTransferLock").GetBoolean().ShouldBeTrue();
        var subDetail = await JsonAsync(await orgAdmin.GetAsync($"/api/v1/findings/{seeded.SubdomainFindingId}"));
        subDetail.GetProperty("asset").GetProperty("httpTitle").GetString().ShouldBe("Shop");

        using var export = await orgAdmin.GetAsync("/api/v1/modules/assetscope/subdomain-mapper/export");
        export.StatusCode.ShouldBe(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        var csv = await export.Content.ReadAsStringAsync();
        csv.ShouldContain(seeded.Subdomain);
        csv.ShouldContain("\"'=cmd"); // formula neutralised
        csv.ShouldNotContain(",\"=cmd");
    }

    [Fact]
    public async Task NewOrganisation_IsScannedAutomatically_AndScanNowJoinsTheWaitingScan()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);

        // Identifiers added with the organisation are verified automatically and the first scan is already waiting.
        var identifiers = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={tenant.Id}&pageSize=100"));
        identifiers.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("status").GetString() == "Verified");
        var domainId = identifiers.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("value").GetString() == tenant.Domain).GetProperty("id").GetGuid();

        var scans = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/scans?organizationId={tenant.Id}"));
        var first = scans.GetProperty("items").EnumerateArray().Single();
        first.GetProperty("status").GetString().ShouldBe("Queued");
        first.GetProperty("trigger").GetString().ShouldBe("Onboarding");
        first.GetProperty("moduleCode").GetString().ShouldBe("assetscope");

        // Scan now while it waits: joins it.
        using var joined = await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope", subModuleCode = "whois-watchguard" });
        joined.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var joinedBody = await JsonAsync(joined);
        joinedBody.GetProperty("alreadyQueued").GetBoolean().ShouldBeTrue();
        var scanId = joinedBody.GetProperty("scanId").GetGuid();
        scanId.ShouldBe(first.GetProperty("id").GetGuid());

        (await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope", subModuleCode = "open-ports" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "mailshield" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var detail = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/scans/{scanId}"));
        detail.GetProperty("scan").GetProperty("organizationName").GetString().ShouldBe(tenant.Name);
        detail.GetProperty("steps").GetArrayLength().ShouldBe(0);

        // The organisation sees its own (non-skipped) scans for "Last scanned".
        using var orgAdmin = Client(app, tenant.AdminToken);
        var own = await JsonAsync(await orgAdmin.GetAsync("/api/v1/scans?module=assetscope"));
        own.EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).ShouldBe(new[] { scanId });

        (await superAdmin.PostAsync($"/api/v1/admin/scans/{scanId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/scans/{scanId}"))).GetProperty("scan").GetProperty("status").GetString().ShouldBe("Cancelled");
        (await superAdmin.PostAsync($"/api/v1/admin/scans/{scanId}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Without a verified domain, Scan now is refused and recorded as Skipped.
        (await superAdmin.DeleteAsync($"/api/v1/admin/identifiers/{domainId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var refused = await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope" });
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(refused)).GetProperty("code").GetString().ShouldBe("no_verified_identifiers");
        var all = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/scans?organizationId={tenant.Id}"));
        all.GetProperty("items").EnumerateArray().Select(s => (s.GetProperty("status").GetString(), s.GetProperty("trigger").GetString()))
            .ShouldContain(("Skipped", "Manual"));

        // Organisation users cannot use the CPanel scan controls.
        (await orgAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope" })).StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
        (await orgAdmin.GetAsync("/api/v1/admin/scans")).StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);

        var audit = await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.OrganizationId == tenant.Id && a.Action.StartsWith("scan.")).Select(a => a.Action).ToListAsync());
        audit.ShouldContain("scan.queued");
        audit.ShouldContain("scan.skipped");
        audit.ShouldContain("scan.cancel-requested");
    }

    [Fact]
    public async Task AnotherOrganisationsDomain_IsHeldForReview_AndNotScanned()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var owner = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var other = await CreateOrganizationAsync(app, superAdmin, ["surfacewatch"]);

        (await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{other.Id}/identifiers", new { items = new[] { new { type = "domain", value = owner.Domain } } }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var list = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={other.Id}&pageSize=100"));
        var held = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("value").GetString() == owner.Domain);
        held.GetProperty("status").GetString().ShouldBe("Pending");
        held.GetProperty("reviewNote").GetString()!.ShouldContain("another organization");

        // A person can still verify it after checking ownership.
        (await superAdmin.PostAsJsonAsync($"/api/v1/admin/identifiers/{held.GetProperty("id").GetGuid()}/review", new { approve = true, note = "Group company, PoA on file" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DomainOfADeletedOrganisation_IsVerifiedAutomatically_AndScanned()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var old = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        (await superAdmin.DeleteAsync($"/api/v1/admin/organizations/{old.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var again = await CreateOrganizationAsync(app, superAdmin, AssetScope);

        (await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{again.Id}/identifiers", new { items = new[] { new { type = "domain", value = old.Domain } } }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var list = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={again.Id}&pageSize=100"));
        list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("value").GetString() == old.Domain)
            .GetProperty("status").GetString().ShouldBe("Verified");

        var status = await JsonAsync(await superAdmin.GetAsync("/api/v1/admin/scanning"));
        status.GetProperty("queued").GetInt32().ShouldBeGreaterThan(0);
        status.TryGetProperty("oldestWaitingSince", out _).ShouldBeTrue(); // no Worker in tests: scans wait
    }

    [Fact]
    public async Task AlertIds_AreNumberedPerOrganisation_WithYearAndMonth()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);

        async Task<string> NewFindingAsync(TestOrganization tenant, string host)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SolvoSky.Easm.Infrastructure.Persistence.EasmDbContext>();
            var clock = scope.ServiceProvider.GetRequiredService<SolvoSky.Easm.Application.Common.Time.IClock>();
            var asset = Asset.Discover(tenant.Id, AssetKind.Subdomain, $"{host}.{tenant.Domain}", tenant.Domain, null, baseline: true, clock.UtcNow);
            db.Assets.Add(asset);
            await db.SaveChangesAsync();

            var writer = new SolvoSky.Easm.Infrastructure.Scanning.FindingWriter(db, clock);
            await writer.UpsertAsync("assetscope", "subdomain-mapper", "subdomain", asset, asset.Value,
                new SolvoSky.Easm.Infrastructure.Scanning.RuleResult(FindingSeverity.Low, null), CancellationToken.None);
            await db.SaveChangesAsync();
            return await db.Findings.IgnoreQueryFilters().Where(f => f.AssetId == asset.Id).Select(f => f.Reference).SingleAsync();
        }

        var month = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).ToString("yyMM", System.Globalization.CultureInfo.InvariantCulture);
        (await NewFindingAsync(a, "one")).ShouldBe($"AS-SD-{month}-0001");
        (await NewFindingAsync(a, "two")).ShouldBe($"AS-SD-{month}-0002");
        (await NewFindingAsync(b, "one")).ShouldBe($"AS-SD-{month}-0001"); // B starts at 1: nothing about A shows
    }

    [Fact]
    public async Task PreloadedFindings_AreUpdated_NotOpenedTwice()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var rule = new SolvoSky.Easm.Infrastructure.Scanning.RuleResult(FindingSeverity.Low, null);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SolvoSky.Easm.Infrastructure.Persistence.EasmDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<SolvoSky.Easm.Application.Common.Time.IClock>();
        var existing = Asset.Discover(tenant.Id, AssetKind.Subdomain, $"old.{tenant.Domain}", tenant.Domain, null, baseline: true, clock.UtcNow);
        var fresh = Asset.Discover(tenant.Id, AssetKind.Subdomain, $"new.{tenant.Domain}", tenant.Domain, null, baseline: true, clock.UtcNow);
        db.Assets.AddRange(existing, fresh);
        await db.SaveChangesAsync();

        var first = new SolvoSky.Easm.Infrastructure.Scanning.FindingWriter(db, clock);
        (await first.UpsertAsync("assetscope", "subdomain-mapper", "subdomain", existing, existing.Value, rule, CancellationToken.None)).ShouldBe(1);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Next scan: both findings looked up in one query, the old one is updated and only the new one is opened.
        var writer = new SolvoSky.Easm.Infrastructure.Scanning.FindingWriter(db, clock);
        await writer.PreloadAsync("assetscope", "subdomain-mapper", "subdomain", [existing, fresh], CancellationToken.None);
        (await writer.UpsertAsync("assetscope", "subdomain-mapper", "subdomain", existing, existing.Value, rule, CancellationToken.None)).ShouldBe(0);
        (await writer.UpsertAsync("assetscope", "subdomain-mapper", "subdomain", fresh, fresh.Value, rule, CancellationToken.None)).ShouldBe(1);
        await db.SaveChangesAsync();

        (await db.Findings.IgnoreQueryFilters().CountAsync(f => f.OrganizationId == tenant.Id)).ShouldBe(2);
    }

    [Fact]
    public async Task History_ShowsAssetChangesAndScans_OnlyToTheOwnOrganisation()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seededA = await SeedAsync(a);
        var seededB = await SeedAsync(b);

        // Two observations of A's subdomain (IP changed), and one scan that saw the finding.
        await factory.WithDbAsync(async db =>
        {
            var finding = await db.Findings.IgnoreQueryFilters().SingleAsync(f => f.Id == seededA.SubdomainFindingId);
            var asset = await db.Assets.IgnoreQueryFilters().SingleAsync(x => x.Id == finding.AssetId);
            var scan = ScanJob.Skipped(a.Id, "assetscope", null, ScanTrigger.Manual, null, null, "test", DateTimeOffset.UtcNow); // any scan row; only one may be queued
            db.ScanJobs.Add(scan);
            db.AssetObservations.Add(AssetObservation.Record(asset, scan.Id, "subdomain", "{\"addresses\":[\"203.0.113.9\"]}", DateTimeOffset.UtcNow.AddDays(-1)));
            db.AssetObservations.Add(AssetObservation.Record(asset, scan.Id, "subdomain", "{\"addresses\":[\"203.0.113.10\"]}", DateTimeOffset.UtcNow));
            db.FindingScans.Add(FindingScan.Record(finding, scan.Id, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            return 0;
        });

        using var adminA = Client(app, a.AdminToken);
        var history = await JsonAsync(await adminA.GetAsync($"/api/v1/findings/{seededA.SubdomainFindingId}/history"));
        history.GetProperty("key").GetString().ShouldBe(string.Empty);
        history.GetProperty("seenInScans").GetInt32().ShouldBe(1);
        var changes = history.GetProperty("changes");
        changes.GetArrayLength().ShouldBe(2);
        changes[0].GetProperty("data").GetProperty("addresses")[0].GetString().ShouldBe("203.0.113.10"); // newest first

        (await adminA.GetAsync($"/api/v1/findings/{seededB.SubdomainFindingId}/history")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ThreatMap_ShowsOnlyTheOwnOrganisationsLocatedAddresses()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var ip = $"9.{Random.Shared.Next(1, 255)}.{Random.Shared.Next(1, 255)}.{Random.Shared.Next(1, 255)}"; // public range

        await factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var host = Asset.Discover(a.Id, AssetKind.Subdomain, $"map.{a.Domain}", a.Domain, null, baseline: true, now);
            host.ObserveResolved(["crtsh"], [ip], [], false, false, false, now);
            db.Assets.Add(host);
            db.Findings.Add(Finding.Open(a.Id, Reference("AS-SD"), "assetscope", "subdomain-mapper", "subdomain", host.Id,
                Fingerprint(host.Value), host.Value, "Non-production / admin host exposed", FindingSeverity.Medium, now));
            if (!await db.IpLocations.AnyAsync(l => l.Ip == ip))
            {
                var location = IpLocation.For(ip);
                location.Apply("test", "IN", "India", "Maharashtra", "Mumbai", 19.076, 72.8777, "AS0", "Example Net", now);
                db.IpLocations.Add(location);
            }

            await db.SaveChangesAsync();
            return 0;
        });

        using var adminA = Client(app, a.AdminToken);
        var map = await JsonAsync(await adminA.GetAsync("/api/v1/dashboard/threat-map"));
        var point = map.GetProperty("points").EnumerateArray().Single(p => p.GetProperty("ips").EnumerateArray().Any(x => x.GetString() == ip));
        point.GetProperty("city").GetString().ShouldBe("Mumbai");
        point.GetProperty("openFindings").GetInt32().ShouldBe(1);
        point.GetProperty("maxSeverity").GetString().ShouldBe("Medium");

        using var adminB = Client(app, b.AdminToken);
        var other = await JsonAsync(await adminB.GetAsync("/api/v1/dashboard/threat-map"));
        other.GetProperty("points").EnumerateArray().Any(p => p.GetProperty("ips").EnumerateArray().Any(x => x.GetString() == ip)).ShouldBeFalse();
    }

    /// <summary>The table columns of RepuTrac come from the scan evidence: without it every address showed "—" and 0/100.</summary>
    [Fact]
    public async Task RepuTracFindings_ShowTheirEvidenceColumns()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["reputrac"]);
        await factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var address = Asset.Discover(tenant.Id, AssetKind.IpAddress, "203.0.113.7", "203.0.113.7", null, baseline: true, now);
            var finding = Finding.Open(tenant.Id, Reference("RT-IP"), "reputrac", "ip-reputation", "ip-reputation", address.Id,
                Fingerprint("203.0.113.7"), "203.0.113.7", "Listed on 1 of 19 blacklists: Barracuda", FindingSeverity.Medium, now);
            finding.SetEvidence("""
                {"summary":"Listed","columns":{"ip":{"text":"203.0.113.7","tone":"neutral"},"score":{"text":"60","tone":"warn"},
                 "country":{"text":"India","tone":"neutral"},"where":{"text":"Listed on Barracuda","tone":"neutral"}},"checks":[]}
                """);
            db.AddRange(address, finding);
            await db.SaveChangesAsync();
            return finding.Id;
        });
        using var orgAdmin = Client(app, tenant.AdminToken);

        var list = await JsonAsync(await orgAdmin.GetAsync("/api/v1/modules/reputrac/ip-reputation/findings"));

        var data = list.GetProperty("items")[0].GetProperty("data");
        data.GetProperty("ip").GetString().ShouldBe("203.0.113.7");
        data.GetProperty("score").GetString().ShouldBe("60");
        data.GetProperty("country").GetString().ShouldBe("India");
        data.GetProperty("where").GetString().ShouldBe("Listed on Barracuda");
    }

    /// <summary>
    /// CPanel "Remove identifier": only the identifier (its results stay in the tool), or the identifier with every
    /// result found for it – deleted in the database, history included, and nothing of another identifier or organisation.
    /// </summary>
    [Fact]
    public async Task RemoveIdentifier_KeepsOrDeletesItsResults()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var other = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var identifiers = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={tenant.Id}&pageSize=100"));
        var domainId = identifiers.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("value").GetString() == tenant.Domain).GetProperty("id").GetGuid();

        Task<Guid> SeedFor(Guid organizationId, string domain, Guid? identifierId) => factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var host = Asset.Discover(organizationId, AssetKind.Subdomain, $"app.{domain}", domain, identifierId, baseline: true, now);
            var finding = Finding.Open(organizationId, Reference("AS-SD"), "assetscope", "subdomain-mapper", "subdomain", host.Id,
                Fingerprint(host.Value), host.Value, null, FindingSeverity.Low, now);
            db.AddRange(host, finding);
            db.FindingEvents.Add(FindingEvent.For(finding, FindingEventKind.Created, null, null, "Low", null));
            await db.SaveChangesAsync();
            return finding.Id;
        });

        var ownFinding = await SeedFor(tenant.Id, tenant.Domain, domainId);
        var otherFinding = await SeedFor(other.Id, other.Domain, null);

        // A finding's history cannot be deleted outside the purge (append-only).
        var blocked = false;
        try
        {
            await factory.WithDbAsync(db => db.FindingEvents.IgnoreQueryFilters().Where(e => e.FindingId == ownFinding).ExecuteDeleteAsync());
        }
        catch (Exception)
        {
            blocked = true;
        }

        blocked.ShouldBeTrue();

        (await superAdmin.DeleteAsync($"/api/v1/admin/identifiers/{domainId}?withResults=true")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await factory.WithDbAsync(async db =>
        {
            (await db.Findings.IgnoreQueryFilters().AnyAsync(f => f.Id == ownFinding)).ShouldBeFalse();
            (await db.FindingEvents.IgnoreQueryFilters().AnyAsync(e => e.FindingId == ownFinding)).ShouldBeFalse();
            (await db.Assets.IgnoreQueryFilters().AnyAsync(a => a.IdentifierId == domainId)).ShouldBeFalse();
            (await db.Findings.IgnoreQueryFilters().AnyAsync(f => f.Id == otherFinding)).ShouldBeTrue(); // another organisation's data stays
            (await db.AuditEntries.AnyAsync(a => a.OrganizationId == tenant.Id && a.Action == "identifier.removed-with-data")).ShouldBeTrue();
            return true;
        });

        // Removing only the identifier keeps what was found.
        var keep = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={other.Id}&pageSize=100"));
        var otherId = keep.GetProperty("items").EnumerateArray().First().GetProperty("id").GetGuid();
        (await superAdmin.DeleteAsync($"/api/v1/admin/identifiers/{otherId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.WithDbAsync(db => db.Findings.IgnoreQueryFilters().AnyAsync(f => f.Id == otherFinding))).ShouldBeTrue();
    }

    /// <summary>CPanel "Delete organisation and all its data": every scan result of it goes, another organisation's stays.</summary>
    [Fact]
    public async Task DeleteOrganizationWithData_DeletesOnlyItsResults()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var other = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var seeded = await SeedAsync(tenant);
        var kept = await SeedAsync(other);

        (await superAdmin.DeleteAsync($"/api/v1/admin/organizations/{tenant.Id}?withResults=true")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await factory.WithDbAsync(async db =>
        {
            (await db.Findings.IgnoreQueryFilters().AnyAsync(f => f.OrganizationId == tenant.Id)).ShouldBeFalse();
            (await db.FindingEvents.IgnoreQueryFilters().AnyAsync(e => e.FindingId == seeded.SubdomainFindingId)).ShouldBeFalse();
            (await db.Assets.IgnoreQueryFilters().AnyAsync(a => a.OrganizationId == tenant.Id)).ShouldBeFalse();
            (await db.Findings.IgnoreQueryFilters().AnyAsync(f => f.Id == kept.SubdomainFindingId)).ShouldBeTrue();
            (await db.AuditEntries.AnyAsync(a => a.OrganizationId == tenant.Id && a.Action == "organization.deleted-with-data")).ShouldBeTrue();
            return true;
        });
    }

    [Fact]
    public async Task KillSwitch_StopsEveryScan()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        try
        {
            using var off = await superAdmin.PutAsJsonAsync("/api/v1/admin/scanning/kill-switch", new { enabled = false });
            off.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await JsonAsync(off)).GetProperty("enabled").GetBoolean().ShouldBeFalse();

            using var refused = await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope" });
            refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await JsonAsync(refused)).GetProperty("code").GetString().ShouldBe("scanning_disabled_platform");
        }
        finally
        {
            (await superAdmin.PutAsJsonAsync("/api/v1/admin/scanning/kill-switch", new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await JsonAsync(await superAdmin.GetAsync("/api/v1/admin/scanning"))).GetProperty("enabled").GetBoolean().ShouldBeTrue();
        using var accepted = await superAdmin.PostAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/scans", new { moduleCode = "assetscope" });
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await JsonAsync(accepted)).GetProperty("status").GetString().ShouldBe(nameof(ScanStatus.Queued));
    }
}
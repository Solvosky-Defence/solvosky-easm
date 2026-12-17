using System.Net;
using System.Text;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Customer Watch List against real PostgreSQL: counts, summary, subdomains and IP addresses found, CSV/PDF export,
/// read access for Org Admins and Analysts, and tenant isolation. Assets are seeded directly (fake scan output).
/// </summary>
public sealed class WatchListApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] AssetScope = ["assetscope"];

    private Task<int> SeedAsync(TestOrganization tenant, string ip) => factory.WithDbAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        var www = Asset.Discover(tenant.Id, AssetKind.Subdomain, $"www.{tenant.Domain}", tenant.Domain, null, baseline: true, now);
        www.ObserveResolved(["crtsh"], [ip, "10.0.0.5"], [], false, false, true, now);
        var root = Asset.Discover(tenant.Id, AssetKind.Domain, tenant.Domain, tenant.Domain, null, baseline: true, now);
        root.ObserveResolved(["dns"], [ip], [], false, false, false, now);
        db.AddRange(www, root);
        return await db.SaveChangesAsync();
    });

    private static async Task<Guid> DomainIdAsync(HttpClient client)
    {
        var list = await JsonAsync(await client.GetAsync("/api/v1/watchlist?pageSize=100"));
        return list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("type").GetString() == "domain").GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task OrgAdminAndAnalyst_SeeCounts_Subdomains_AndAddressesFound()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        await SeedAsync(tenant, "9.9.9.9");
        using var orgAdmin = Client(app, tenant.AdminToken);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));

        foreach (var client in new[] { orgAdmin, analyst })
        {
            var list = await JsonAsync(await client.GetAsync("/api/v1/watchlist?pageSize=100"));
            var domain = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("type").GetString() == "domain");
            domain.GetProperty("subdomains").GetInt32().ShouldBe(1);
            domain.GetProperty("addresses").GetInt32().ShouldBe(1); // the private 10.0.0.5 is not shown
            var keyword = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("type").GetString() == "keyword");
            // Keywords have no subdomain count; the API leaves empty values out of the JSON.
            keyword.TryGetProperty("subdomains", out var keywordSubdomains).ShouldBeFalse(keywordSubdomains.ToString());

            var summary = await JsonAsync(await client.GetAsync("/api/v1/watchlist/summary"));
            summary.GetProperty("identifiers").GetInt32().ShouldBe(2);
            summary.GetProperty("subdomains").GetInt32().ShouldBe(1);
            summary.GetProperty("addresses").GetInt32().ShouldBe(1);
            summary.GetProperty("discovery").GetArrayLength().ShouldBe(30);
            summary.GetProperty("discovery")[29].GetProperty("subdomains").GetInt32().ShouldBe(1); // www, found today
            summary.GetProperty("openAlerts").GetProperty("total").GetInt32().ShouldBe(0);
            domain.GetProperty("openAlerts").GetProperty("critical").GetInt32().ShouldBe(0);
        }

        // Tabs: only the tab's types, and the tab counts in the summary.
        var domains = await JsonAsync(await orgAdmin.GetAsync("/api/v1/watchlist?group=domains"));
        domains.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("type").GetString()).ShouldBe(new[] { "domain" });
        var keywords = await JsonAsync(await orgAdmin.GetAsync("/api/v1/watchlist?group=keywords"));
        keywords.GetProperty("totalCount").GetInt64().ShouldBe(1);
        var groups = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/watchlist/summary"))).GetProperty("groups");
        groups.GetProperty("domains").GetInt32().ShouldBe(1);
        groups.GetProperty("keywords").GetInt32().ShouldBe(1);
        groups.GetProperty("bin").GetInt32().ShouldBe(0);
        (await orgAdmin.GetAsync("/api/v1/watchlist?group=passwords")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Trends behind the cards: today's running totals match the summary.
        var trends = await JsonAsync(await analyst.GetAsync("/api/v1/watchlist/trends?days=7"));
        trends.GetProperty("days").GetArrayLength().ShouldBe(7);
        trends.GetProperty("subdomains")[6].GetInt32().ShouldBe(1);
        trends.GetProperty("addresses")[6].GetInt32().ShouldBe(1);
        (await analyst.GetAsync("/api/v1/watchlist/trends?days=365")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // "Subdomains" tab: every subdomain found, with the main domain under it.
        var found = await JsonAsync(await analyst.GetAsync("/api/v1/watchlist/subdomains"));
        var foundRow = found.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        foundRow.GetProperty("name").GetString().ShouldBe($"www.{tenant.Domain}");
        foundRow.GetProperty("domain").GetString().ShouldBe(tenant.Domain);
        (await orgAdmin.GetAsync("/api/v1/watchlist/subdomains?sort=passwordHash")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var id = await DomainIdAsync(orgAdmin);
        var subdomains = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/subdomains"));
        var row = subdomains.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("name").GetString().ShouldBe($"www.{tenant.Domain}");
        row.GetProperty("state").GetString().ShouldBe("Active");
        row.GetProperty("addresses").EnumerateArray().Select(a => a.GetString()).ShouldBe(new[] { "9.9.9.9" });

        var addresses = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/addresses"));
        var address = addresses.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        address.GetProperty("ip").GetString().ShouldBe("9.9.9.9");
        address.GetProperty("hostCount").GetInt32().ShouldBe(2);

        // Asset detail page: overview, alerts and history.
        var profile = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/profile"));
        profile.GetProperty("identifier").GetProperty("value").GetString().ShouldBe(tenant.Domain);
        profile.GetProperty("dns").GetProperty("a").EnumerateArray().Select(a => a.GetString()).ShouldBe(new[] { "9.9.9.9" });
        profile.GetProperty("scanHealth").GetProperty("scansLast30Days").GetInt32().ShouldBeGreaterThanOrEqualTo(0);
        var assetTrends = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/trends?days=7"));
        assetTrends.GetProperty("subdomains")[6].GetInt32().ShouldBe(1);

        // SpiderMap: every identifier first, then one identifier's hosts, their IPs and networks.
        var spider = await JsonAsync(await analyst.GetAsync("/api/v1/watchlist/spider"));
        var spiderDomain = spider.GetProperty("identifiers").EnumerateArray().Single(i => i.GetProperty("label").GetString() == tenant.Domain);
        spiderDomain.GetProperty("key").GetString().ShouldBe(id.ToString());
        spiderDomain.GetProperty("childrenTotal").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        var spiderBranch = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/spider"));
        var www = spiderBranch.GetProperty("children").EnumerateArray().Single(c => c.GetProperty("label").GetString() == $"www.{tenant.Domain}");
        www.GetProperty("children").EnumerateArray().Select(c => c.GetProperty("label").GetString()).ShouldBe(new[] { "9.9.9.9" });
        var findings = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/findings"));
        findings.GetProperty("totalCount").GetInt64().ShouldBe(0);
        var history = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/history"));
        history.EnumerateArray().Select(e => e.GetProperty("kind").GetString()).ShouldContain("added");
        history.EnumerateArray().Select(e => e.GetProperty("kind").GetString()).ShouldContain("discovered");
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/findings?sort=title")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/findings?checks=surfacewatch/open-ports")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/findings?checks=bad")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/findings?module=vulnintel")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/findings?module=Bad%20Code")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var findingSummary = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/findings/summary"));
        findingSummary.GetProperty("open").GetProperty("total").GetInt32().ShouldBe(0);
        findingSummary.GetProperty("modules").GetArrayLength().ShouldBe(0);
        var web = await JsonAsync(await analyst.GetAsync($"/api/v1/watchlist/{id}/web-security"));
        web.GetProperty("admin").GetProperty("total").GetInt32().ShouldBe(0);
        web.GetProperty("firewall").GetProperty("state").GetString().ShouldBe("Not checked");
        var linked = await JsonAsync(await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/linked-domains"));
        linked.GetProperty("totalCount").GetInt64().ShouldBe(0); // a domain has no linked domains

        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/subdomains?state=Nope")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/addresses?sort=passwordHash")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"/api/v1/watchlist/{id}/subdomains?pageSize=101")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Export_DownloadsCsvAndPdf_ForEveryView()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        await SeedAsync(tenant, "9.9.9.9");
        using var orgAdmin = Client(app, tenant.AdminToken);

        using var csv = await orgAdmin.GetAsync("/api/v1/watchlist/export?view=subdomains&format=csv");
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        csv.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        csv.Content.Headers.ContentDisposition!.FileName!.ShouldContain("assetscope-subdomains-");
        csv.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await csv.Content.ReadAsStringAsync()).ShouldContain($"www.{tenant.Domain}");

        foreach (var view in new[] { "identifiers", "addresses" })
        {
            using var pdf = await orgAdmin.GetAsync($"/api/v1/watchlist/export?view={view}&format=pdf");
            pdf.StatusCode.ShouldBe(HttpStatusCode.OK);
            pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
            Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..5]).ShouldBe("%PDF-");
        }

        (await orgAdmin.GetAsync("/api/v1/watchlist/export?view=everything")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync("/api/v1/watchlist/export?format=docx")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OtherOrganisations_AreNotFound_AndNeverAppearInCountsOrExports()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        var b = await CreateOrganizationAsync(app, superAdmin, AssetScope);
        await SeedAsync(b, "1.1.1.1");
        using var adminA = Client(app, a.AdminToken);
        using var adminB = Client(app, b.AdminToken);
        var idOfB = await DomainIdAsync(adminB);

        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/subdomains")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/addresses")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/profile")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/findings")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/findings/summary")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/web-security")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/history")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/trends")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.GetAsync($"/api/v1/watchlist/{idOfB}/spider")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var spiderA = await JsonAsync(await adminA.GetAsync("/api/v1/watchlist/spider"));
        spiderA.GetProperty("identifiers").EnumerateArray().ShouldNotContain(i => i.GetProperty("key").GetString() == idOfB.ToString());

        var summaryA = await JsonAsync(await adminA.GetAsync("/api/v1/watchlist/summary"));
        summaryA.GetProperty("subdomains").GetInt32().ShouldBe(0);
        summaryA.GetProperty("addresses").GetInt32().ShouldBe(0);

        var export = await (await adminA.GetAsync("/api/v1/watchlist/export?view=addresses&format=csv")).Content.ReadAsStringAsync();
        export.ShouldNotContain("1.1.1.1");
        export.ShouldNotContain(b.Domain);
    }

    [Fact]
    public async Task WatchListDetails_NeedSignIn_AndAnOrganisation()
    {
        await using var app = NoMfa(factory);
        using var anonymous = Client(app);
        foreach (var path in new[] { "/api/v1/watchlist/summary", $"/api/v1/watchlist/{Guid.NewGuid()}/subdomains", "/api/v1/watchlist/export" })
        {
            (await anonymous.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        (await superAdmin.GetAsync("/api/v1/watchlist/summary")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Organisation workspace against real PostgreSQL: /me, permission checks, module access and the tenant isolation
/// suite (SEC-AZ-03/04/05/06/07). An organisation must never see or detect another organisation's data.
/// </summary>
public sealed class WorkspaceApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] TwoModules = ["assetscope", "surfacewatch"];

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task WorkspaceEndpoints_RequireSignIn()
    {
        await using var app = NoMfa(factory);
        using var anonymous = Client(app);

        foreach (var path in new[] { "/api/v1/me", "/api/v1/workspace/modules", "/api/v1/watchlist", "/api/v1/catalog/modules" })
        {
            (await anonymous.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
        }
    }

    [Fact]
    public async Task Me_ReturnsOwnUserOrganisationModulesAndPermissions_WithoutSecrets()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var orgAdmin = Client(app, tenant.AdminToken);

        using var response = await orgAdmin.GetAsync("/api/v1/me");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var raw = await response.Content.ReadAsStringAsync();
        var me = await JsonAsync(response);

        me.GetProperty("user").GetProperty("email").GetString().ShouldBe(tenant.AdminEmail);
        me.GetProperty("user").GetProperty("role").GetString().ShouldBe("OrgAdmin");
        var organization = me.GetProperty("organization");
        organization.GetProperty("id").GetGuid().ShouldBe(tenant.Id);
        organization.GetProperty("name").GetString().ShouldBe(tenant.Name);
        organization.GetProperty("rootDomain").GetString().ShouldBe(tenant.Domain);
        organization.GetProperty("plan").GetString().ShouldBe("Professional");
        organization.GetProperty("subscriptionStatus").GetString().ShouldBe("Active");

        Strings(me.GetProperty("modules")).ShouldBe(TwoModules);

        var permissions = Strings(me.GetProperty("permissions"));
        permissions.ShouldBe(Permissions.DefaultMatrix[UserRole.OrgAdmin].Order(StringComparer.Ordinal).ToArray());
        permissions.ShouldNotContain(Permissions.AdminPanelAccess);
        permissions.ShouldNotContain(Permissions.ScansStart);
        permissions.ShouldNotContain(Permissions.WatchListManage);

        foreach (var forbidden in new[] { "password", "hash", "stamp", "mfa", "token", "session" })
        {
            raw.ShouldNotContain(forbidden, Case.Insensitive);
        }
    }

    [Fact]
    public async Task Me_GivesAnalystsFewerPermissions()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));

        var me = await JsonAsync(await analyst.GetAsync("/api/v1/me"));
        me.GetProperty("user").GetProperty("role").GetString().ShouldBe("Analyst");
        var permissions = Strings(me.GetProperty("permissions"));
        permissions.ShouldContain(Permissions.FindingsView);
        permissions.ShouldContain(Permissions.WatchListView);
        permissions.ShouldNotContain(Permissions.UsersAnalystCreate);
        permissions.ShouldNotContain(Permissions.SettingsOrganizationManage);
        permissions.ShouldNotContain(Permissions.FindingsSensitiveReveal);
        permissions.ShouldNotContain(Permissions.PoaUpload);
    }

    [Fact]
    public async Task Me_ForSuperAdmin_HasEveryPermissionAndNoOrganisation()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));

        var me = await JsonAsync(await superAdmin.GetAsync("/api/v1/me"));
        me.GetProperty("user").GetProperty("role").GetString().ShouldBe("SuperAdmin");
        me.TryGetProperty("organization", out _).ShouldBeFalse();
        Strings(me.GetProperty("permissions")).Length.ShouldBe(Permissions.All.Count);
        Strings(me.GetProperty("modules")).ShouldContain("mailshield");
    }

    [Fact]
    public async Task WorkspaceModules_AreLimitedToTheSubscription()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var orgAdmin = Client(app, tenant.AdminToken);

        var modules = await JsonAsync(await orgAdmin.GetAsync("/api/v1/workspace/modules"));
        modules.EnumerateArray().Select(m => m.GetProperty("code").GetString()).ShouldBe(TwoModules);

        (await orgAdmin.GetAsync("/api/v1/workspace/modules/surfacewatch")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var disabled = await orgAdmin.GetAsync("/api/v1/workspace/modules/mailshield");
        disabled.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await JsonAsync(disabled)).GetProperty("code").GetString().ShouldBe("module_disabled");

        (await orgAdmin.GetAsync("/api/v1/workspace/modules/no-such-module")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await orgAdmin.GetAsync("/api/v1/workspace/modules/..%2Fadmin")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task WatchList_ShowsOnlyTheOwnOrganisation_AndHidesOthersAsNotFound()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        var b = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var adminA = Client(app, a.AdminToken);
        using var analystB = Client(app, await AnalystTokenAsync(app, superAdmin, b.Id));

        var listA = await JsonAsync(await adminA.GetAsync("/api/v1/watchlist?pageSize=100"));
        var valuesA = listA.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("value").GetString()).ToList();
        valuesA.ShouldContain(a.Domain);
        valuesA.ShouldNotContain(b.Domain);
        listA.GetProperty("totalCount").GetInt64().ShouldBe(2);

        var listB = await JsonAsync(await analystB.GetAsync("/api/v1/watchlist?pageSize=100"));
        listB.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("value").GetString()).ShouldContain(b.Domain);
        listB.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("value").GetString()).ShouldNotContain(a.Domain);

        // B's identifier, looked up by ID from organisation A: 404, exactly like an ID that does not exist.
        var adminItems = await JsonAsync(await superAdmin.GetAsync($"/api/v1/admin/identifiers?organizationId={b.Id}"));
        var idOfB = adminItems.GetProperty("items")[0].GetProperty("id").GetGuid();
        (await analystB.GetAsync($"/api/v1/watchlist/{idOfB}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var crossTenant = await adminA.GetAsync($"/api/v1/watchlist/{idOfB}");
        crossTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var missing = await adminA.GetAsync($"/api/v1/watchlist/{Guid.NewGuid()}");
        (await crossTenant.Content.ReadAsStringAsync()).Contains(b.Domain, StringComparison.Ordinal).ShouldBeFalse();
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The organisation comes from the token only: a header naming B changes nothing (SEC-AZ-03).
        using var spoof = new HttpRequestMessage(HttpMethod.Get, "/api/v1/watchlist?pageSize=100");
        spoof.Headers.Add("X-Organization-Id", b.Id.ToString());
        var spoofed = await JsonAsync(await adminA.SendAsync(spoof));
        spoofed.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("value").GetString()).ShouldNotContain(b.Domain);
    }

    [Fact]
    public async Task WatchList_Search_CannotReachOtherOrganisations()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var a = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        var b = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var adminA = Client(app, a.AdminToken);

        var result = await JsonAsync(await adminA.GetAsync($"/api/v1/watchlist?search={b.Domain[..12]}"));
        result.GetProperty("totalCount").GetInt64().ShouldBe(0);
    }

    [Fact]
    public async Task WatchList_RejectsInvalidQueries()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, TwoModules);
        using var orgAdmin = Client(app, tenant.AdminToken);

        (await orgAdmin.GetAsync("/api/v1/watchlist?pageSize=101")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync("/api/v1/watchlist?status=Nope")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync("/api/v1/watchlist?sort=passwordHash")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SuperAdmin_WithoutAnOpenOrganisation_GetsNoTenantData()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        await CreateOrganizationAsync(app, superAdmin, TwoModules);

        using var response = await superAdmin.GetAsync("/api/v1/watchlist");
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("organization_required");
    }

    [Fact]
    public async Task TenantFilter_ShowsNoTenantRows_WithoutAnOrganisation()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        await CreateOrganizationAsync(app, superAdmin, TwoModules);

        // Outside a request there is no organisation: the global filter must return nothing (deny by default).
        var (filtered, all) = await factory.WithDbAsync(async db =>
            (await db.Identifiers.CountAsync(), await db.Identifiers.IgnoreQueryFilters().CountAsync()));
        all.ShouldBeGreaterThan(0);
        filtered.ShouldBe(0);
    }

    [Fact]
    public async Task RolePermissions_AreSeededFromTheMatrix()
    {
        var rows = await factory.WithDbAsync(db => db.RolePermissions.AsNoTracking().ToListAsync());
        var codes = await factory.WithDbAsync(db => db.Permissions.AsNoTracking().Select(p => p.Code).ToListAsync());

        foreach (var (role, expected) in Permissions.DefaultMatrix)
        {
            rows.Where(r => r.Role == role).Select(r => r.PermissionCode).Order(StringComparer.Ordinal)
                .ShouldBe(expected.Order(StringComparer.Ordinal));
        }

        rows.ShouldAllBe(r => codes.Contains(r.PermissionCode));
    }
}
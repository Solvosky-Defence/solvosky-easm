using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>CPanel → Platform settings against real PostgreSQL: access, saving, audit, modules and the kill switch's identity check.</summary>
public sealed class SettingsApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Settings = "/api/v1/admin/settings";

    private Task<List<string>> AuditAsync(string action) =>
        factory.WithDbAsync(db => db.AuditEntries.IgnoreQueryFilters().Where(a => a.Action == action).Select(a => a.Summary).ToListAsync());

    [Fact]
    public async Task OnlySuperAdmins_CanReadOrChangeSettings()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["assetscope"]);

        using var anonymous = Client(app);
        (await anonymous.GetAsync($"{Settings}/general")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var orgAdmin = Client(app, tenant.AdminToken);
        (await orgAdmin.GetAsync($"{Settings}/general")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await orgAdmin.PutAsJsonAsync($"{Settings}/module-order", new { codes = new[] { "assetscope" } })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GeneralSettings_AreSaved_Audited_AndUsed()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));

        using var saved = await superAdmin.PutAsJsonAsync($"{Settings}/general", new { trialDays = 30, invitationExpiryHours = 48, timeZone = "Asia/Dubai" });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        var body = await JsonAsync(saved);
        body.GetProperty("trialDays").GetInt32().ShouldBe(30);
        body.GetProperty("lastChange").GetProperty("by").GetString().ShouldBe("Platform Admin");

        (await JsonAsync(await superAdmin.GetAsync("/api/v1/me"))).GetProperty("timeZone").GetString().ShouldBe("Asia/Dubai");
        (await AuditAsync("settings.changed")).ShouldContain(s => s.Contains("15 → 30"));

        using var refused = await superAdmin.PutAsJsonAsync($"{Settings}/general", new { trialDays = 0, invitationExpiryHours = 48, timeZone = "Asia/Dubai" });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ScanningSettings_StoreOnlyWhatChanged()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var before = await JsonAsync(await superAdmin.GetAsync($"{Settings}/scanning"));
        Names(before.GetProperty("serverDefaults")).ShouldContain("portScan");

        using var saved = await superAdmin.PutAsJsonAsync($"{Settings}/scanning", new
        {
            dailyManualLimit = before.GetProperty("dailyManualLimit").GetInt32(),
            autoScans = before.GetProperty("autoScans").GetBoolean(),
            autoIntervalHours = before.GetProperty("autoIntervalHours").GetInt32(),
            parallelScans = before.GetProperty("parallelScans").GetInt32(),
            dnsPerSecond = before.GetProperty("dnsPerSecond").GetInt32(),
            httpPerSecond = before.GetProperty("httpPerSecond").GetInt32(),
            portScan = !before.GetProperty("portScan").GetBoolean(),
            wafProbe = before.GetProperty("wafProbe").GetBoolean(),
            ipLocation = before.GetProperty("ipLocation").GetBoolean(),
        });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());

        var after = await JsonAsync(saved);
        after.GetProperty("portScan").GetBoolean().ShouldBe(!before.GetProperty("portScan").GetBoolean());
        Names(after.GetProperty("serverDefaults")).ShouldNotContain("portScan");
        Names(after.GetProperty("serverDefaults")).ShouldContain("wafProbe");
    }

    [Fact]
    public async Task Modules_AreRenamedHiddenAndReordered_AndTheRegistryFollows()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var modules = (await JsonAsync(await superAdmin.GetAsync($"{Settings}/modules"))).GetProperty("modules").EnumerateArray().ToList();
        var infraSight = modules.Single(m => Code(m) == "infrasight");

        using var renamed = await superAdmin.PutAsJsonAsync($"{Settings}/modules/infrasight", Update(infraSight, "Infra View", "Active"));
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK, await renamed.Content.ReadAsStringAsync());
        (await RegistryAsync(superAdmin)).ShouldContain(m => m.GetProperty("name").GetString() == "Infra View");

        // A module without a scanner cannot go live.
        var brandGuard = modules.Single(m => Code(m) == "brandguard");
        using var refused = await superAdmin.PutAsJsonAsync($"{Settings}/modules/brandguard", Update(brandGuard, "BrandGuard", "Active"));
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(refused)).GetProperty("code").GetString().ShouldBe("module_without_scanner");

        var codes = modules.Select(Code).Reverse().ToList();
        using var reordered = await superAdmin.PutAsJsonAsync($"{Settings}/module-order", new { codes });
        reordered.StatusCode.ShouldBe(HttpStatusCode.OK, await reordered.Content.ReadAsStringAsync());
        (await JsonAsync(reordered)).GetProperty("modules").EnumerateArray().Select(Code).ShouldBe(codes);

        using var incomplete = await superAdmin.PutAsJsonAsync($"{Settings}/module-order", new { codes = codes.Take(2) });
        incomplete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task HidingAModule_DoesNotBlockEditingOrganisationsThatHaveIt()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["assetscope", "vulnintel"]);
        var vulnIntel = (await JsonAsync(await superAdmin.GetAsync($"{Settings}/modules"))).GetProperty("modules").EnumerateArray().Single(m => Code(m) == "vulnintel");

        (await superAdmin.PutAsJsonAsync($"{Settings}/modules/vulnintel", Update(vulnIntel, "VulnIntel", "Hidden"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RegistryAsync(superAdmin)).ShouldNotContain(m => Code(m) == "vulnintel");

        using var edited = await superAdmin.PutAsJsonAsync($"/api/v1/admin/organizations/{tenant.Id}/subscription", new
        {
            plan = "Professional",
            modules = new[] { "assetscope", "vulnintel" },
            term = "OneYear",
            startsOn = Today,
            amount = 1000m,
            status = "Active",
        });
        edited.IsSuccessStatusCode.ShouldBeTrue(await edited.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PlanDefaults_ApplyToNewOrganisationsOnly()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var existing = await CreateOrganizationAsync(app, superAdmin, ["assetscope"]);
        var before = await IdentifierAllowanceAsync(superAdmin, existing.Id);

        using var saved = await superAdmin.PutAsJsonAsync($"{Settings}/plans/Professional", new { orgAdmins = 2, analysts = 20, identifiers = before + 50, modules = new[] { "mailshield", "assetscope" } });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        var plan = (await JsonAsync(saved)).GetProperty("plans").EnumerateArray().Single(p => p.GetProperty("plan").GetString() == "Professional");
        Names(plan.GetProperty("modules")).ShouldBe(new[] { "assetscope", "mailshield" }, ignoreOrder: true);

        var created = await CreateOrganizationAsync(app, superAdmin, ["assetscope"]);
        (await IdentifierAllowanceAsync(superAdmin, created.Id)).ShouldBe(before + 50);
        (await IdentifierAllowanceAsync(superAdmin, existing.Id)).ShouldBe(before);

        using var unknownModule = await superAdmin.PutAsJsonAsync($"{Settings}/plans/Starter", new { orgAdmins = 1, analysts = 4, identifiers = 10, modules = new[] { "no-such-module" } });
        unknownModule.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        using var unknownPlan = await superAdmin.PutAsJsonAsync($"{Settings}/plans/99", new { orgAdmins = 1, analysts = 4, identifiers = 10, modules = Array.Empty<string>() });
        unknownPlan.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SwitchingAnIdentifierTypeOff_StopsNewOnes_AndKeepsExistingOnes()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["assetscope"]);
        var identifiers = $"/api/v1/admin/organizations/{tenant.Id}/identifiers";
        (await superAdmin.PostAsJsonAsync(identifiers, new { items = new[] { new { type = "bin-number", value = "411111" } } })).IsSuccessStatusCode.ShouldBeTrue();

        using var off = await superAdmin.PutAsJsonAsync($"{Settings}/identifier-types", await TypesAsync(superAdmin, binActive: false));
        off.StatusCode.ShouldBe(HttpStatusCode.OK, await off.Content.ReadAsStringAsync());
        var bin = (await JsonAsync(off)).GetProperty("types").EnumerateArray().Single(t => Code(t) == "bin-number");
        bin.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        bin.GetProperty("inUse").GetInt32().ShouldBeGreaterThanOrEqualTo(1);

        using var refused = await superAdmin.PostAsJsonAsync(identifiers, new { items = new[] { new { type = "bin-number", value = "422222" } } });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await superAdmin.PutAsJsonAsync($"{Settings}/identifier-types", await TypesAsync(superAdmin, binActive: true))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await superAdmin.PostAsJsonAsync(identifiers, new { items = new[] { new { type = "bin-number", value = "422222" } } })).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task KillSwitch_NeedsThePasswordAgain()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));

        using var missing = await superAdmin.PutAsJsonAsync("/api/v1/admin/scanning/kill-switch", new { enabled = false });
        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var wrong = await superAdmin.PutAsJsonAsync("/api/v1/admin/scanning/kill-switch", new { enabled = false, password = "not-the-password" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(wrong)).GetProperty("code").GetString().ShouldBe("reauthentication_failed");

        (await JsonAsync(await superAdmin.GetAsync("/api/v1/admin/scanning"))).GetProperty("enabled").GetBoolean().ShouldBeTrue();
    }

    private static string Code(JsonElement module) => module.GetProperty("code").GetString()!;

    private static List<string?> Names(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()).ToList();

    private static async Task<List<JsonElement>> RegistryAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/catalog/modules"))).EnumerateArray().ToList();

    private static async Task<int> IdentifierAllowanceAsync(HttpClient client, Guid organizationId) =>
        (await JsonAsync(await client.GetAsync($"/api/v1/admin/organizations/{organizationId}"))).GetProperty("allowances").GetProperty("identifiers").GetInt32();

    private static async Task<object> TypesAsync(HttpClient client, bool binActive) => new
    {
        types = (await JsonAsync(await client.GetAsync($"{Settings}/identifier-types"))).GetProperty("types").EnumerateArray()
            .Select(t => new { code = Code(t), name = t.GetProperty("name").GetString(), isActive = Code(t) == "bin-number" ? binActive : t.GetProperty("isActive").GetBoolean() })
            .ToList(),
    };

    private static object Update(JsonElement module, string name, string status) => new
    {
        name,
        status,
        subModules = module.GetProperty("subModules").EnumerateArray()
            .Select(s => new { code = Code(s), name = s.GetProperty("name").GetString(), status = s.GetProperty("status").GetString() })
            .ToList(),
    };
}
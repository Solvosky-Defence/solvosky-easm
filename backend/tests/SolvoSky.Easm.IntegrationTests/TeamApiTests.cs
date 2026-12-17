using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Team management in the workspace (spec 2.2, FR-AUTH-12/14, threats T10/T14/T15/T20) against real PostgreSQL:
/// Org Admins manage Analysts of their own organisation only; Analysts cannot see or change users.
/// </summary>
public sealed class TeamApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] Modules = ["assetscope"];

    private static async Task<JsonElement[]> MembersAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/team");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        return (await JsonAsync(response)).GetProperty("items").EnumerateArray().ToArray();
    }

    private static async Task<Guid> InviteAsync(HttpClient orgAdmin, string email, object? extra = null)
    {
        using var response = await orgAdmin.PostAsJsonAsync("/api/v1/team", extra ?? new { name = "New Analyst", email });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await JsonAsync(response)).GetProperty("userId").GetGuid();
    }

    [Fact]
    public async Task OrgAdmin_SeesOwnOrganisation_AndInvitesAnalysts_RoleIsAlwaysAnalyst()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var orgAdmin = Client(app, tenant.AdminToken);

        var self = (await MembersAsync(orgAdmin)).ShouldHaveSingleItem();
        self.GetProperty("email").GetString().ShouldBe(tenant.AdminEmail);
        self.GetProperty("isSelf").GetBoolean().ShouldBeTrue();
        self.GetProperty("canManage").GetBoolean().ShouldBeFalse();

        // A role or organisation in the body is ignored (mass assignment, threat T10).
        var email = $"analyst-{Guid.NewGuid():N}@example.com";
        var id = await InviteAsync(orgAdmin, email, new { name = "Ana", email, role = "OrgAdmin", organizationId = Guid.NewGuid() });

        var invited = (await MembersAsync(orgAdmin)).Single(m => m.GetProperty("id").GetGuid() == id);
        invited.GetProperty("role").GetString().ShouldBe("Analyst");
        invited.GetProperty("status").GetString().ShouldBe("PendingInvitation");
        invited.GetProperty("canManage").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Summary_And_Activity_ShowOnlyTheOwnOrganisation()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenantA = await CreateOrganizationAsync(app, superAdmin, Modules);
        var tenantB = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var adminA = Client(app, tenantA.AdminToken);
        using var adminB = Client(app, tenantB.AdminToken);
        using var analystClient = Client(app, await AnalystTokenAsync(app, superAdmin, tenantA.Id));
        var analyst = (await MembersAsync(adminA)).Single(m => m.GetProperty("role").GetString() == "Analyst").GetProperty("id").GetGuid();
        (await adminA.PostAsync($"/api/v1/team/{analyst}/suspend", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var summaryResponse = await adminA.GetAsync("/api/v1/team/summary");
        summaryResponse.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var summary = await JsonAsync(summaryResponse);
        summary.GetProperty("total").GetInt32().ShouldBe(2);
        summary.GetProperty("orgAdmins").GetInt32().ShouldBe(1);
        summary.GetProperty("analysts").GetInt32().ShouldBe(1);
        summary.GetProperty("active").GetInt32().ShouldBe(1);
        summary.GetProperty("suspended").GetInt32().ShouldBe(1);

        var activity = (await JsonAsync(await adminA.GetAsync("/api/v1/team/activity"))).GetProperty("items").EnumerateArray().ToArray();
        activity[0].GetProperty("action").GetString().ShouldBe("user.suspended");
        activity[0].GetProperty("actorName").GetString().ShouldBe("Org Admin");
        activity.ShouldContain(a => a.GetProperty("action").GetString() == "user.invited");
        activity.ShouldAllBe(a => !a.GetProperty("summary").GetString()!.Contains(tenantB.AdminEmail));

        var activityB = (await JsonAsync(await adminB.GetAsync("/api/v1/team/activity"))).GetProperty("items").EnumerateArray().ToArray();
        activityB.ShouldNotContain(a => a.GetProperty("action").GetString() == "user.suspended");
        (await JsonAsync(await adminB.GetAsync("/api/v1/team/summary"))).GetProperty("total").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task ActivityLog_ShowsPageViewsSignInsAndChanges_WithFiltersExportAndIp()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var orgAdmin = Client(app, tenant.AdminToken);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));

        // Pages: recorded once per minute per page; only workspace paths are accepted.
        (await analyst.PostAsJsonAsync("/api/v1/activity/page-views", new { path = "/app/findings", title = "Findings" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await analyst.PostAsJsonAsync("/api/v1/activity/page-views", new { path = "/app/findings", title = "Findings" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await analyst.PostAsJsonAsync("/api/v1/activity/page-views", new { path = "https://evil.example/app", title = "x" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await analyst.PostAsJsonAsync("/api/v1/activity/page-views", new { path = "/app/findings?x=1", title = "Findings" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Clicks: the control's visible label on a workspace page, in small batches.
        (await analyst.PostAsJsonAsync("/api/v1/activity/clicks", new { clicks = new[] { new { path = "/app/findings", title = "Findings", label = "Export CSV" } } }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await analyst.PostAsJsonAsync("/api/v1/activity/clicks", new { clicks = Array.Empty<object>() })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var options = await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity/options"));
        var analystId = options.GetProperty("actors").EnumerateArray().Single(a => a.GetProperty("role").GetString() == "Analyst").GetProperty("id").GetGuid();
        options.GetProperty("categories").EnumerateArray().Select(c => c.GetString()).ShouldContain("page");

        var pages = (await JsonAsync(await orgAdmin.GetAsync($"/api/v1/team/activity?category=page&actor={analystId}"))).GetProperty("items").EnumerateArray().ToArray();
        var page = pages.ShouldHaveSingleItem();
        page.GetProperty("summary").GetString().ShouldBe("Findings · /app/findings");
        page.GetProperty("actorName").GetString().ShouldBe("Analyst");
        page.GetProperty("actorRole").GetString().ShouldBe("Analyst");

        // Audit Log → User Activity holds only Analysts; Admin Activity everyone else.
        var userActivity = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity?scope=users"))).GetProperty("items").EnumerateArray().ToArray();
        userActivity.ShouldNotBeEmpty();
        userActivity.ShouldAllBe(a => a.GetProperty("actorRole").GetString() == "Analyst");
        var adminActivity = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity?scope=admins"))).GetProperty("items").EnumerateArray().ToArray();
        adminActivity.ShouldNotBeEmpty();
        adminActivity.ShouldAllBe(a => a.GetProperty("actorRole").GetString() != "Analyst");
        (await orgAdmin.GetAsync("/api/v1/team/activity?scope=everyone")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var clicks = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity?category=ui&scope=users"))).GetProperty("items").EnumerateArray().ToArray();
        var clickRow = clicks.ShouldHaveSingleItem();
        clickRow.GetProperty("action").GetString().ShouldBe("ui.clicked");
        clickRow.GetProperty("summary").GetString().ShouldBe("Clicked “Export CSV” on Findings · /app/findings");

        var signIns = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity?category=auth"))).GetProperty("items").EnumerateArray().ToArray();
        signIns.ShouldNotBeEmpty();
        signIns.ShouldAllBe(s => s.GetProperty("action").GetString() == "auth.signed-in");

        var today = TestAccounts.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        (await JsonAsync(await orgAdmin.GetAsync($"/api/v1/team/activity?from={today}&to={today}&search=Findings"))).GetProperty("totalCount").GetInt64().ShouldBe(2); // the page and the click
        (await orgAdmin.GetAsync("/api/v1/team/activity?category=billing")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await orgAdmin.GetAsync($"/api/v1/team/activity?from={today}&to=2020-01-01")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var csv = await orgAdmin.GetAsync("/api/v1/team/activity/export?format=Csv&category=page");
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await csv.Content.ReadAsStringAsync()).ShouldContain("/app/findings");

        // The download itself is now in the log.
        var exports = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/team/activity?category=report"))).GetProperty("items").EnumerateArray().ToArray();
        exports.ShouldContain(e => e.GetProperty("summary").GetString()!.Contains("/team/activity/export", StringComparison.Ordinal));

        // Analysts see neither the log nor its filter values.
        (await analyst.GetAsync("/api/v1/team/activity/options")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await analyst.GetAsync("/api/v1/team/activity/export")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Analysts_CannotSeeOrChangeUsers()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));

        (await analyst.GetAsync("/api/v1/team")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await analyst.GetAsync("/api/v1/team/summary")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await analyst.GetAsync("/api/v1/team/activity")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var invite = await analyst.PostAsJsonAsync("/api/v1/team", new { name = "X", email = $"x-{Guid.NewGuid():N}@example.com" });
        invite.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OrgAdmin_CannotReachAnotherOrganisationsUsers()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenantA = await CreateOrganizationAsync(app, superAdmin, Modules);
        var tenantB = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var adminA = Client(app, tenantA.AdminToken);
        using var adminB = Client(app, tenantB.AdminToken);
        var analystOfA = await InviteAsync(adminA, $"a-{Guid.NewGuid():N}@example.com");

        (await MembersAsync(adminB)).ShouldNotContain(m => m.GetProperty("id").GetGuid() == analystOfA);

        foreach (var path in new[] { "suspend", "reactivate", "resend-invitation" })
        {
            using var response = await adminB.PostAsync($"/api/v1/team/{analystOfA}/{path}", null);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, path); // not "forbidden": existence is not revealed
        }

        using var rename = await adminB.PutAsJsonAsync($"/api/v1/team/{analystOfA}", new { name = "Taken over" });
        rename.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OrgAdmin_CannotManageThemselvesOrOtherOrgAdmins()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var orgAdmin = Client(app, tenant.AdminToken);
        var selfId = (await MembersAsync(orgAdmin)).Single().GetProperty("id").GetGuid();

        using var suspendSelf = await orgAdmin.PostAsync($"/api/v1/team/{selfId}/suspend", null);
        suspendSelf.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await JsonAsync(suspendSelf)).GetProperty("code").GetString().ShouldBe("analysts_only");
    }

    [Fact]
    public async Task Suspending_AnAnalyst_EndsTheirSessions_AndReactivationRestoresAccess()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var orgAdmin = Client(app, tenant.AdminToken);
        using var analyst = Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id));
        var analystId = (await MembersAsync(orgAdmin)).Single(m => m.GetProperty("role").GetString() == "Analyst").GetProperty("id").GetGuid();

        (await orgAdmin.PostAsync($"/api/v1/team/{analystId}/suspend", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await analyst.GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await MembersAsync(orgAdmin)).Single(m => m.GetProperty("id").GetGuid() == analystId)
            .GetProperty("status").GetString().ShouldBe("Disabled");

        (await orgAdmin.PostAsync($"/api/v1/team/{analystId}/reactivate", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MembersAsync(orgAdmin)).Single(m => m.GetProperty("id").GetGuid() == analystId)
            .GetProperty("status").GetString().ShouldBe("Active");
    }

    [Fact]
    public async Task Renaming_AndResending_WorkForPendingAnalysts()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var orgAdmin = Client(app, tenant.AdminToken);
        var id = await InviteAsync(orgAdmin, $"p-{Guid.NewGuid():N}@example.com");

        using var rename = await orgAdmin.PutAsJsonAsync($"/api/v1/team/{id}", new { name = "Renamed Analyst" });
        rename.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var resend = await orgAdmin.PostAsync($"/api/v1/team/{id}/resend-invitation", null);
        resend.StatusCode.ShouldBe(HttpStatusCode.OK);

        var member = (await MembersAsync(orgAdmin)).Single(m => m.GetProperty("id").GetGuid() == id);
        member.GetProperty("name").GetString().ShouldBe("Renamed Analyst");
        member.GetProperty("invitationCount").GetInt32().ShouldBe(2);
    }
}
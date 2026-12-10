using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>Super Admin accounts and sessions against real PostgreSQL (two-step verification off, see AuthFlowTests).</summary>
public sealed class SuperAdminApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Accounts = "/api/v1/admin/super-admins";

    private static readonly object Confirm = new { password = Password };

    private static async Task<JsonElement> FindAsync(HttpClient client, Guid id) =>
        (await JsonAsync(await client.GetAsync(Accounts))).EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == id);

    private static async Task<(Guid Id, string Token)> AddAndActivateAsync(HttpClient superAdmin, HttpClient anonymous)
    {
        var email = $"second-{Guid.NewGuid():N}@example.com";
        using var added = await superAdmin.PostAsJsonAsync(Accounts, new { name = "Second Admin", email, password = Password });
        added.StatusCode.ShouldBe(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        var body = await JsonAsync(added);
        var token = await ActivateAsync(anonymous, "/api/v1/auth/admin/login", email, body.GetProperty("temporaryPassword").GetString()!);
        return (body.GetProperty("userId").GetGuid(), token);
    }

    [Fact]
    public async Task AddDisableAndReactivate_AndSessionsEndAtOnce()
    {
        await using var app = NoMfa(factory);
        using var first = Client(app, await SuperAdminTokenAsync(factory, app));
        using var anonymous = Client(app);
        var (id, token) = await AddAndActivateAsync(first, anonymous);
        using var second = Client(app, token);

        var account = await FindAsync(first, id);
        account.GetProperty("status").GetString().ShouldBe("Active");
        account.GetProperty("isYou").GetBoolean().ShouldBeFalse();
        account.GetProperty("sessions").GetArrayLength().ShouldBe(1);

        (await first.PostAsJsonAsync($"{Accounts}/{id}/disable", Confirm)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await second.GetAsync(Accounts)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await FindAsync(first, id)).GetProperty("sessions").GetArrayLength().ShouldBe(0);

        (await first.PostAsJsonAsync($"{Accounts}/{id}/reactivate", Confirm)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FindAsync(first, id)).GetProperty("status").GetString().ShouldBe("Active");
    }

    [Fact]
    public async Task EndingASession_SignsOutThatDeviceOnly()
    {
        await using var app = NoMfa(factory);
        using var first = Client(app, await SuperAdminTokenAsync(factory, app));
        using var anonymous = Client(app);
        var (id, token) = await AddAndActivateAsync(first, anonymous);
        using var second = Client(app, token);
        var session = (await FindAsync(first, id)).GetProperty("sessions").EnumerateArray().Single();

        // Nobody ends the session they are using.
        using var own = await second.DeleteAsync($"{Accounts}/{id}/sessions/{session.GetProperty("id").GetGuid()}");
        own.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await first.DeleteAsync($"{Accounts}/{id}/sessions/{session.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await second.GetAsync(Accounts)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await first.GetAsync(Accounts)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SensitiveActions_NeedThePassword_AndNobodyDisablesThemselves()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var you = (await JsonAsync(await superAdmin.GetAsync(Accounts))).EnumerateArray().Single(a => a.GetProperty("isYou").GetBoolean());
        you.GetProperty("sessions").EnumerateArray().Single().GetProperty("isCurrent").GetBoolean().ShouldBeTrue();

        using var self = await superAdmin.PostAsJsonAsync($"{Accounts}/{you.GetProperty("id").GetGuid()}/disable", Confirm);
        self.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(self)).GetProperty("code").GetString().ShouldBe("cannot_disable_yourself");

        using var wrong = await superAdmin.PostAsJsonAsync(Accounts, new { name = "Nobody", email = $"nobody-{Guid.NewGuid():N}@example.com", password = "not-the-password" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(wrong)).GetProperty("code").GetString().ShouldBe("reauthentication_failed");
    }

    [Fact]
    public async Task OrganisationUsers_HaveNoAccess_AndCannotBeManagedHere()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, ["assetscope"]);
        using var orgAdmin = Client(app, tenant.AdminToken);
        (await orgAdmin.GetAsync(Accounts)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await orgAdmin.GetAsync("/api/v1/admin/settings/integrations")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var orgAdminId = (await JsonAsync(await orgAdmin.GetAsync("/api/v1/me"))).GetProperty("user").GetProperty("id").GetGuid();
        (await superAdmin.PostAsJsonAsync($"{Accounts}/{orgAdminId}/disable", Confirm)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Integrations_ReportMissingKeys_WithoutCallingAnyone()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));

        var status = await JsonAsync(await superAdmin.GetAsync("/api/v1/admin/settings/integrations"));
        status.GetProperty("providers").EnumerateArray().All(p => !p.GetProperty("configured").GetBoolean()).ShouldBeTrue();

        (await JsonAsync(await superAdmin.PostAsync("/api/v1/admin/settings/integrations/abuseipdb/test", null))).GetProperty("ok").GetBoolean().ShouldBeFalse();
        (await JsonAsync(await superAdmin.PostAsync("/api/v1/admin/settings/integrations/test-email", null))).GetProperty("ok").GetBoolean().ShouldBeFalse();
        (await superAdmin.PostAsync("/api/v1/admin/settings/integrations/unknown/test", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
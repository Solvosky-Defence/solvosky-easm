using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Lost authenticator reset (FR-AUTH-09, threat T23) against real PostgreSQL: only an administrator may reset, only
/// after confirming their own identity (replay-protected code, or password without MFA); the user's sessions end, old
/// recovery codes die and the next sign-in must set up a new authenticator. Audited.
/// </summary>
public sealed class MfaResetTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] Modules = ["assetscope"];

    [Fact]
    public async Task SuperAdmin_ResetsAnOrgAdminsAuthenticator_AfterConfirmingTheirOwnIdentity()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app)); // no MFA → confirms with the password
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        var (_, _, adminToken) = await EnrolMfaAsync(tenant.AdminEmail);
        using var adminSession = Client(factory, adminToken);
        var adminId = await UserIdAsync(adminSession);

        using var wrong = await superAdmin.PostAsJsonAsync($"/api/v1/admin/users/{adminId}/reset-mfa", new { password = "not-my-password-123" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(wrong)).GetProperty("code").GetString().ShouldBe("reauth_failed");
        (await adminSession.GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.OK); // nothing changed

        using var reset = await superAdmin.PostAsJsonAsync($"/api/v1/admin/users/{adminId}/reset-mfa", new { password = Password });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        // Sessions ended; the next sign-in must set up a new authenticator.
        (await adminSession.GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var strict = Client(factory);
        using var login = await strict.PostAsJsonAsync("/api/v1/auth/login", new { email = tenant.AdminEmail, password = Password, captchaToken = FakeTurnstileVerifier.ValidToken });
        (await JsonAsync(login)).GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.EnrolMfa));

        var user = await factory.WithDbAsync(db => db.Users.SingleAsync(u => u.Id == adminId));
        user.MfaEnabledAt.ShouldBeNull();
        user.MfaSecretProtected.ShouldBeNull();
        (await factory.WithDbAsync(db => db.RecoveryCodes.CountAsync(c => c.UserId == adminId && c.UsedAt == null))).ShouldBe(0);
        (await factory.WithDbAsync(db => db.AuditEntries.CountAsync(a => a.TargetId == adminId && a.Action == "user.mfa-reset"))).ShouldBe(1);

        // Nothing left to reset.
        using var again = await superAdmin.PostAsJsonAsync($"/api/v1/admin/users/{adminId}/reset-mfa", new { password = Password });
        (await JsonAsync(again)).GetProperty("code").GetString().ShouldBe("mfa_not_set_up");
    }

    [Fact]
    public async Task OrgAdmin_ResetsTheirAnalyst_WithAFreshCode_ReplayedCodesFail()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenant = await CreateOrganizationAsync(app, superAdmin, Modules);
        var analystEmail = await UserEmailAsync(Client(app, await AnalystTokenAsync(app, superAdmin, tenant.Id)));
        var (adminSecret, adminStep, adminToken) = await EnrolMfaAsync(tenant.AdminEmail);
        var (_, _, analystToken) = await EnrolMfaAsync(analystEmail);
        using var orgAdmin = Client(factory, adminToken);
        using var analyst = Client(factory, analystToken);
        var analystId = await UserIdAsync(analyst);

        // The code the Org Admin just used to set up the app is spent (replay protection).
        using var replay = await orgAdmin.PostAsJsonAsync($"/api/v1/team/{analystId}/reset-mfa", new { code = Totp.ComputeCode(adminSecret, adminStep) });
        (await JsonAsync(replay)).GetProperty("code").GetString().ShouldBe("reauth_failed");

        using var reset = await orgAdmin.PostAsJsonAsync($"/api/v1/team/{analystId}/reset-mfa", new { code = Totp.ComputeCode(adminSecret, adminStep + 1) });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());
        (await analyst.GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OnlyAdministrators_OfTheSameOrganisation_CanReset()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var tenantA = await CreateOrganizationAsync(app, superAdmin, Modules);
        var tenantB = await CreateOrganizationAsync(app, superAdmin, Modules);
        using var analystA = Client(app, await AnalystTokenAsync(app, superAdmin, tenantA.Id));
        using var adminA = Client(app, tenantA.AdminToken);
        using var adminB = Client(app, tenantB.AdminToken);
        var analystAId = await UserIdAsync(analystA);
        var adminAId = await UserIdAsync(adminA);

        // An Analyst has no user-management permission.
        using var byAnalyst = await analystA.PostAsJsonAsync($"/api/v1/team/{adminAId}/reset-mfa", new { password = Password });
        byAnalyst.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // An Org Admin cannot reset their own or another organisation's users.
        using var self = await adminA.PostAsJsonAsync($"/api/v1/team/{adminAId}/reset-mfa", new { password = Password });
        self.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var otherOrg = await adminB.PostAsJsonAsync($"/api/v1/team/{analystAId}/reset-mfa", new { password = Password });
        otherOrg.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // A customer token never reaches the CPanel endpoint.
        using var cpanel = await adminA.PostAsJsonAsync($"/api/v1/admin/users/{analystAId}/reset-mfa", new { password = Password });
        cpanel.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    /// <summary>Signs in with the password (MFA required) and sets up an authenticator; returns its secret and the session.</summary>
    private async Task<(byte[] Secret, long Step, string AccessToken)> EnrolMfaAsync(string email)
    {
        using var client = Client(factory);
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, captchaToken = FakeTurnstileVerifier.ValidToken });
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        var signIn = await JsonAsync(login);
        signIn.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.EnrolMfa));
        var stepToken = signIn.GetProperty("stepToken").GetString();

        using var setup = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken });
        var secret = SecretFromUri((await JsonAsync(setup)).GetProperty("otpAuthUri").GetString()!);
        var step = Totp.TimeStep(DateTimeOffset.UtcNow);
        using var confirm = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/confirm", new { stepToken, code = Totp.ComputeCode(secret, step) });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
        return (secret, step, (await JsonAsync(confirm)).GetProperty("accessToken").GetString()!);
    }

    private static async Task<Guid> UserIdAsync(HttpClient client) =>
        (await MeAsync(client)).GetProperty("id").GetGuid();

    private static async Task<string> UserEmailAsync(HttpClient client)
    {
        using (client)
        {
            return (await MeAsync(client)).GetProperty("email").GetString()!;
        }
    }

    private static async Task<JsonElement> MeAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/me");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await JsonAsync(response)).GetProperty("user");
    }

    private static byte[] SecretFromUri(string otpAuthUri)
    {
        var query = otpAuthUri[(otpAuthUri.IndexOf('?', StringComparison.Ordinal) + 1)..];
        var secret = query.Split('&').Single(p => p.StartsWith("secret=", StringComparison.Ordinal))["secret=".Length..];
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var output = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in secret.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                output.Add((byte)(buffer >> (bits - 8)));
                bits -= 8;
            }
        }

        return [.. output];
    }
}
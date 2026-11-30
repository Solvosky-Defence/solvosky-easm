using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// End-to-end sign-in against real PostgreSQL (Login & User Management spec, acceptance criteria 5):
/// activation, MFA, separate login surfaces, refresh rotation with theft detection, sign-out and session checks.
/// </summary>
public sealed class AuthFlowTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string StrongPassword = "violet-harbour-lamp-93!";

    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
        AllowAutoRedirect = false,
    });

    private async Task<(string Email, string TemporaryPassword)> NewSuperAdminAsync()
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<CreateSuperAdminHandler>()
            .HandleAsync(new CreateSuperAdminCommand(email, "Platform Admin", AllowAdditional: true), CancellationToken.None);
        return (email, result.TemporaryPassword);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body);

    private static Dictionary<string, string> Cookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Select(v => v.Split(';')[0].Split('=', 2)).Where(p => p.Length == 2 && p[1].Length > 0).ToDictionary(p => p[0], p => p[1])
            : [];

    private static byte[] SecretFromUri(string otpAuthUri)
    {
        var query = otpAuthUri[(otpAuthUri.IndexOf('?', StringComparison.Ordinal) + 1)..];
        var secret = query.Split('&').Single(p => p.StartsWith("secret=", StringComparison.Ordinal))["secret=".Length..];
        return Base32Decode(secret);
    }

    private static byte[] Base32Decode(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var output = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in input.TrimEnd('='))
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

    private static string Code(byte[] secret, int stepOffset = 0) =>
        Totp.ComputeCode(secret, Totp.TimeStep(DateTimeOffset.UtcNow) + stepOffset);

    /// <summary>Runs activation for a new Super Admin and returns everything later steps need.</summary>
    private async Task<(string Email, byte[] Secret, JsonElement Session, Dictionary<string, string> Cookies, string ActivationCode)> ActivateSuperAdminAsync(HttpClient client)
    {
        var (email, temporaryPassword) = await NewSuperAdminAsync();

        using var login = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var step = await JsonAsync(login);
        step.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.SetPassword));

        using var password = await PostAsync(client, "/api/v1/auth/activation/password", new { stepToken = step.GetProperty("stepToken").GetString(), newPassword = StrongPassword });
        password.StatusCode.ShouldBe(HttpStatusCode.OK);
        var enrolStep = (await JsonAsync(password)).GetProperty("stepToken").GetString();

        using var setup = await PostAsync(client, "/api/v1/auth/activation/mfa/setup", new { stepToken = enrolStep });
        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        var secret = SecretFromUri((await JsonAsync(setup)).GetProperty("otpAuthUri").GetString()!);

        var activationCode = Code(secret);
        using var confirm = await PostAsync(client, "/api/v1/auth/activation/mfa/confirm", new { stepToken = enrolStep, code = activationCode });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (email, secret, await JsonAsync(confirm), Cookies(confirm), activationCode);
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string accessToken)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private static HttpRequestMessage CookieRequest(string url, Dictionary<string, string> cookies, bool withCsrf = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
        if (withCsrf && cookies.TryGetValue("ssd_csrf", out var csrf))
        {
            request.Headers.Add("X-CSRF-Token", csrf);
        }

        return request;
    }

    [Fact]
    public async Task Activation_RequiresPasswordThenMfa_AndReturnsSessionWithRecoveryCodes()
    {
        using var client = Client();

        var (_, _, session, cookies, _) = await ActivateSuperAdminAsync(client);

        session.GetProperty("accessToken").GetString().ShouldNotBeNullOrEmpty();
        session.GetProperty("recoveryCodes").GetArrayLength().ShouldBe(RecoveryCodes.Count);
        session.GetProperty("user").GetProperty("role").GetString().ShouldBe(nameof(UserRole.SuperAdmin));
        cookies.ShouldContainKey("__Secure-ssd_rt");
        cookies.ShouldContainKey("ssd_csrf");

        using var me = await client.SendAsync(Authorized(HttpMethod.Get, "/api/v1/auth/session", session.GetProperty("accessToken").GetString()!));
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(me)).GetProperty("surface").GetString().ShouldBe(nameof(LoginSurface.CPanel));
    }

    [Fact]
    public async Task TemporaryPassword_CanRestartAnInterruptedActivation_ButStopsWorkingOnceOwnPasswordIsSet()
    {
        using var client = Client();
        var (email, temporaryPassword) = await NewSuperAdminAsync();
        var body = new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken };

        using var first = await PostAsync(client, "/api/v1/auth/admin/login", body);
        var firstStep = (await JsonAsync(first)).GetProperty("stepToken").GetString();

        // The tab was closed or reloaded: signing in again with the temporary password restarts activation …
        using var again = await PostAsync(client, "/api/v1/auth/admin/login", body);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        var againJson = await JsonAsync(again);
        againJson.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.SetPassword));
        var secondStep = againJson.GetProperty("stepToken").GetString();

        // … and the step token of the abandoned attempt no longer works.
        using var stale = await PostAsync(client, "/api/v1/auth/activation/password", new { stepToken = firstStep, newPassword = StrongPassword });
        stale.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var set = await PostAsync(client, "/api/v1/auth/activation/password", new { stepToken = secondStep, newPassword = StrongPassword });
        set.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Once the own password is set, the temporary password is consumed for good.
        using var replay = await PostAsync(client, "/api/v1/auth/admin/login", body);
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await JsonAsync(replay)).GetProperty("code").GetString().ShouldBe(AuthenticationFailedException.InvalidCredentialsCode);
    }

    [Fact]
    public async Task MfaSwitchedOff_SignsInAfterThePassword_AndAsksForTheAuthenticatorOnceSwitchedBackOn()
    {
        await using var noMfa = factory.WithWebHostBuilder(b => b.UseSetting("Auth:RequireMfa", "false"));
        using var client = noMfa.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });
        var (email, temporaryPassword) = await NewSuperAdminAsync();

        using var login = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        var step = await JsonAsync(login);
        step.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.SetPassword));

        // Activation ends after the own password: session started, no recovery codes (no authenticator yet).
        using var password = await PostAsync(client, "/api/v1/auth/activation/password", new { stepToken = step.GetProperty("stepToken").GetString(), newPassword = StrongPassword });
        password.StatusCode.ShouldBe(HttpStatusCode.OK);
        var done = await JsonAsync(password);
        done.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.Done));
        done.GetProperty("session").GetProperty("accessToken").GetString().ShouldNotBeNullOrEmpty();
        done.GetProperty("session").TryGetProperty("recoveryCodes", out _).ShouldBeFalse(); // nulls are omitted
        Cookies(password).ShouldContainKey("__Secure-ssd_rt");

        // Later sign-ins: password only.
        using var again = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = StrongPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        (await JsonAsync(again)).GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.Done));

        // MFA required again (the default): the same account must now set up the authenticator.
        using var strictClient = Client();
        using var strict = await PostAsync(strictClient, "/api/v1/auth/admin/login", new { email, password = StrongPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        var enrol = await JsonAsync(strict);
        enrol.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.EnrolMfa));
        enrol.TryGetProperty("session", out _).ShouldBeFalse();

        using var setup = await PostAsync(strictClient, "/api/v1/auth/activation/mfa/setup", new { stepToken = enrol.GetProperty("stepToken").GetString() });
        var secret = SecretFromUri((await JsonAsync(setup)).GetProperty("otpAuthUri").GetString()!);
        using var confirm = await PostAsync(strictClient, "/api/v1/auth/activation/mfa/confirm", new { stepToken = enrol.GetProperty("stepToken").GetString(), code = Code(secret) });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await JsonAsync(confirm)).GetProperty("recoveryCodes").GetArrayLength().ShouldBe(RecoveryCodes.Count);
    }

    [Fact]
    public async Task WeakPassword_IsRejectedDuringActivation()
    {
        using var client = Client();
        var (email, temporaryPassword) = await NewSuperAdminAsync();
        using var login = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        var stepToken = (await JsonAsync(login)).GetProperty("stepToken").GetString();

        using var weak = await PostAsync(client, "/api/v1/auth/activation/password", new { stepToken, newPassword = "short" });

        weak.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MissingCaptcha_IsRejected()
    {
        using var client = Client();
        var (email, temporaryPassword) = await NewSuperAdminAsync();

        using var response = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = temporaryPassword, captchaToken = "wrong" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("captcha_failed");
    }

    [Fact]
    public async Task SuperAdmin_CannotUseTheCustomerLogin_AndCustomer_CannotUseCPanel()
    {
        using var client = Client();
        var (email, temporaryPassword) = await NewSuperAdminAsync();

        using var superAdminOnCustomer = await PostAsync(client, "/api/v1/auth/login", new { email, password = temporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        superAdminOnCustomer.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Customer account (Analyst) with a known temporary password.
        const string analystTemporaryPassword = "Analyst-Temporary-Password-1";
        var analystEmail = $"analyst-{Guid.NewGuid():N}@example.com";
        await factory.WithDbAsync(async db =>
        {
            var hasher = factory.Services.GetRequiredService<IPasswordHasher>();
            var organization = Organization.Create($"Example Org {Guid.NewGuid():N}");
            var analyst = User.InviteOrganizationUser(EmailAddress.Create(analystEmail), "Analyst", UserRole.Analyst, organization.Id);
            analyst.IssueInvitation(hasher.Hash(analystTemporaryPassword), DateTimeOffset.UtcNow, TimeSpan.FromHours(24));
            db.Organizations.Add(organization);
            db.Users.Add(analyst);
            return await db.SaveChangesAsync();
        });

        using var customerOnCPanel = await PostAsync(client, "/api/v1/auth/admin/login", new { email = analystEmail, password = analystTemporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        customerOnCPanel.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var customerOnCustomer = await PostAsync(client, "/api/v1/auth/login", new { email = analystEmail, password = analystTemporaryPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        customerOnCustomer.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnknownEmail_AndWrongPassword_GetTheSameResponse()
    {
        using var client = Client();
        var (email, _) = await NewSuperAdminAsync();

        using var unknown = await PostAsync(client, "/api/v1/auth/admin/login", new { email = "nobody@example.com", password = StrongPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        using var wrong = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = StrongPassword, captchaToken = FakeTurnstileVerifier.ValidToken });

        unknown.StatusCode.ShouldBe(wrong.StatusCode);
        (await JsonAsync(unknown)).GetProperty("detail").GetString().ShouldBe((await JsonAsync(wrong)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task SignIn_NeedsTotp_RejectsReplayedCode_AndAcceptsRecoveryCodeOnce()
    {
        using var client = Client();
        var (email, secret, activated, _, activationCode) = await ActivateSuperAdminAsync(client);

        async Task<string> PasswordStepAsync()
        {
            using var login = await PostAsync(client, "/api/v1/auth/admin/login", new { email, password = StrongPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
            login.StatusCode.ShouldBe(HttpStatusCode.OK);
            var step = await JsonAsync(login);
            step.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.Mfa));
            return step.GetProperty("stepToken").GetString()!;
        }

        // The exact code used for activation must not work again.
        using var replay = await PostAsync(client, "/api/v1/auth/mfa/verify", new { stepToken = await PasswordStepAsync(), code = activationCode });
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // The next time step is new → accepted.
        using var next = await PostAsync(client, "/api/v1/auth/mfa/verify", new { stepToken = await PasswordStepAsync(), code = Code(secret, 1) });
        next.StatusCode.ShouldBe(HttpStatusCode.OK);

        var recoveryCode = activated.GetProperty("recoveryCodes")[0].GetString();
        using var recovery = await PostAsync(client, "/api/v1/auth/mfa/verify", new { stepToken = await PasswordStepAsync(), recoveryCode });
        using var recoveryAgain = await PostAsync(client, "/api/v1/auth/mfa/verify", new { stepToken = await PasswordStepAsync(), recoveryCode });

        recovery.StatusCode.ShouldBe(HttpStatusCode.OK);
        recoveryAgain.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_RotatesTokens_NeedsCsrf_AndReuseRevokesTheSession()
    {
        using var client = Client();
        var (_, _, session, cookies, _) = await ActivateSuperAdminAsync(client);
        var firstAccessToken = session.GetProperty("accessToken").GetString()!;

        using var withoutCsrf = await client.SendAsync(CookieRequest("/api/v1/auth/refresh", cookies, withCsrf: false));
        withoutCsrf.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var refreshed = await client.SendAsync(CookieRequest("/api/v1/auth/refresh", cookies));
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        Cookies(refreshed)["__Secure-ssd_rt"].ShouldNotBe(cookies["__Secure-ssd_rt"]);

        // Presenting the old (already used) refresh token again = theft → whole session revoked.
        using var reuse = await client.SendAsync(CookieRequest("/api/v1/auth/refresh", cookies));
        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var afterRevoke = await client.SendAsync(Authorized(HttpMethod.Get, "/api/v1/auth/session", firstAccessToken));
        afterRevoke.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_EndsTheSessionImmediately()
    {
        using var client = Client();
        var (_, _, session, cookies, _) = await ActivateSuperAdminAsync(client);
        var accessToken = session.GetProperty("accessToken").GetString()!;

        using var logout = await client.SendAsync(CookieRequest("/api/v1/auth/logout", cookies));
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var after = await client.SendAsync(Authorized(HttpMethod.Get, "/api/v1/auth/session", accessToken));
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ForgedOrMissingToken_IsRejected()
    {
        using var client = Client();

        using var missing = await client.GetAsync("/api/v1/auth/session");
        using var forged = await client.SendAsync(Authorized(HttpMethod.Get, "/api/v1/auth/session", "eyJhbGciOiJub25lIn0.eyJzdWIiOiJ4In0."));

        missing.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        forged.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
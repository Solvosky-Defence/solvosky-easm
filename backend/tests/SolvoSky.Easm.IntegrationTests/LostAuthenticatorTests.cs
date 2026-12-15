using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// "Lost your authenticator?" with an e-mailed code, against real PostgreSQL with the authenticator required: the
/// code works once and only for the newest request, wrong codes count, the old authenticator and every session end,
/// and the person sets up a new authenticator straight away.
/// </summary>
public sealed partial class LostAuthenticatorTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] Modules = ["assetscope"];
    private readonly CapturingEmailSender _sender = new();

    [Fact]
    public async Task EmailCode_ReplacesTheAuthenticator_EndsSessions_AndWorksOnce()
    {
        var email = await ActiveOrgAdminAsync();
        await using var app = StrictWithEmail();
        var (_, oldSession) = await EnrolMfaAsync(app, email);
        using var client = Client(app);

        var mfaStep = await PasswordStepAsync(client, email, expectedNext: "Mfa");
        using var lost = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = mfaStep });
        lost.StatusCode.ShouldBe(HttpStatusCode.OK, await lost.Content.ReadAsStringAsync());
        var challenge = await JsonAsync(lost);
        challenge.GetProperty("maskedEmail").GetString().ShouldNotBe(email); // masked, never the full address
        var recoveryStep = challenge.GetProperty("stepToken").GetString()!;

        await ProcessAsync(app);
        var sent = _sender.For(email).ShouldHaveSingleItem();
        sent.Subject.ShouldBe("Your SolvoSky Defender verification code");
        sent.Html.ShouldNotContain("href=\""); // the code is typed in, never clicked
        var code = CodeIn(sent);

        // Only the hash is stored.
        (await factory.WithDbAsync(db => db.EmailOtps.AnyAsync(o => o.CodeHash.Contains(code)))).ShouldBeFalse();

        // A wrong code counts and changes nothing.
        using var wrong = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost/verify", new { stepToken = recoveryStep, code = code == "000000" ? "111111" : "000000" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Client(app, oldSession).GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var verify = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost/verify", new { stepToken = recoveryStep, code });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK, await verify.Content.ReadAsStringAsync());
        var next = await JsonAsync(verify);
        next.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.EnrolMfa));

        // Every older session ended; the same code cannot be used again.
        (await Client(app, oldSession).GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var again = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost/verify", new { stepToken = recoveryStep, code });
        again.IsSuccessStatusCode.ShouldBeFalse();

        // The person sets up the new authenticator right away and gets new recovery codes.
        var enrolStep = next.GetProperty("stepToken").GetString();
        using var setup = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken = enrolStep });
        var secret = SecretFromUri((await JsonAsync(setup)).GetProperty("otpAuthUri").GetString()!);
        using var confirm = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/confirm", new { stepToken = enrolStep, code = Totp.ComputeCode(secret, Totp.TimeStep(DateTimeOffset.UtcNow)) });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
        (await JsonAsync(confirm)).GetProperty("recoveryCodes").GetArrayLength().ShouldBe(RecoveryCodes.Count);

        // The person is told, and the action is audited without the code.
        await ProcessAsync(app);
        _sender.For(email).ShouldContain(e => e.Subject == MfaResetEmail.Subject);
        var audit = await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.Action.StartsWith("user.mfa-")).Select(a => a.Summary).ToListAsync());
        audit.ShouldContain(s => s.Contains("reset by e-mail code", StringComparison.Ordinal));
        audit.ShouldNotContain(s => s.Contains(code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task OnlyTheNewestCodeWorks_AndRequestsAreLimited()
    {
        var email = await ActiveOrgAdminAsync();
        await using var app = StrictWithEmail();
        await EnrolMfaAsync(app, email);
        using var client = Client(app);
        var step = await PasswordStepAsync(client, email, expectedNext: "Mfa");

        async Task<string> RequestAsync()
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = step });
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            step = (await JsonAsync(response)).GetProperty("stepToken").GetString()!;
            await ProcessAsync(app);
            return CodeIn(_sender.For(email).Last());
        }

        var first = await RequestAsync();
        var second = await RequestAsync();
        if (first != second)
        {
            using var old = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost/verify", new { stepToken = step, code = first });
            old.IsSuccessStatusCode.ShouldBeFalse(); // replaced by the newer code
        }

        await RequestAsync(); // third code this hour
        using var fourth = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = step });
        fourth.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(fourth)).GetProperty("code").GetString().ShouldBe("too_many_codes");
    }

    [Fact]
    public async Task AfterTheEmailCode_ThePasswordAlone_CannotSetUpTheNewAuthenticator()
    {
        // Security audit 2026-12-14 (X-1344b64247 / X-262f44a3f7): someone with only the password must not slip in
        // between the owner's e-mail proof and the owner's new authenticator.
        var email = await ActiveOrgAdminAsync();
        await using var app = StrictWithEmail();
        await EnrolMfaAsync(app, email);
        using var owner = Client(app);
        var ownerEnrolStep = await ResetByEmailCodeAsync(app, owner, email);

        using var attacker = Client(app);
        var attackerStep = await PasswordStepAsync(attacker, email, expectedNext: "Mfa"); // not "EnrolMfa"
        using var setup = await attacker.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken = attackerStep });
        setup.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var code = await attacker.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { stepToken = attackerStep, code = "123456" });
        code.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(code)).GetProperty("code").GetString().ShouldBe("new_authenticator_pending");

        // The owner's step from the e-mailed code still works and finishes the set-up.
        using var ownerSetup = await owner.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken = ownerEnrolStep });
        ownerSetup.StatusCode.ShouldBe(HttpStatusCode.OK, await ownerSetup.Content.ReadAsStringAsync());
        var secret = SecretFromUri((await JsonAsync(ownerSetup)).GetProperty("otpAuthUri").GetString()!);
        using var confirm = await owner.PostAsJsonAsync("/api/v1/auth/activation/mfa/confirm", new { stepToken = ownerEnrolStep, code = Totp.ComputeCode(secret, Totp.TimeStep(DateTimeOffset.UtcNow)) });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnOwnerWhoAbandonedTheSetUp_ProvesTheEmailAgain_AndFinishes()
    {
        var email = await ActiveOrgAdminAsync();
        await using var app = StrictWithEmail();
        await EnrolMfaAsync(app, email);
        using var client = Client(app);
        await ResetByEmailCodeAsync(app, client, email); // set-up step dropped (tab closed)

        var newStep = await ResetByEmailCodeAsync(app, client, email); // next sign-in: code step, then e-mail again
        using var setup = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken = newStep });
        setup.StatusCode.ShouldBe(HttpStatusCode.OK, await setup.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AfterAnEmailPasswordReset_TheAuthenticatorCannotAlsoBeResetByEmail()
    {
        // Security audit 2026-12-14 (X-beb7c0c5a7): the mailbox alone must not replace both sign-in factors.
        var email = await ActiveOrgAdminAsync();
        await using var app = StrictWithEmail();
        await EnrolMfaAsync(app, email);
        await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == email);
            user.ResetPassword(user.PasswordHash!, DateTimeOffset.UtcNow); // as "Forgot password" does, same password kept
            return await db.SaveChangesAsync();
        });

        using var client = Client(app);
        var mfaStep = await PasswordStepAsync(client, email, expectedNext: "Mfa");
        using var lost = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = mfaStep });
        lost.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(lost)).GetProperty("code").GetString().ShouldBe("recently_reset");
        await ProcessAsync(app);
        _sender.For(email).ShouldNotContain(e => e.Subject == "Your SolvoSky Defender verification code");
    }

    [Fact]
    public async Task WithoutAPasswordStep_NoCodeIsSent()
    {
        await using var app = StrictWithEmail();
        using var client = Client(app);
        using var response = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = "forged-or-expired" });
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<string> ActiveOrgAdminAsync()
    {
        await using var manual = NoMfa(factory);
        using var superAdmin = Client(manual, await SuperAdminTokenAsync(factory, manual));
        return (await CreateOrganizationAsync(manual, superAdmin, Modules)).AdminEmail;
    }

    /// <summary>Authenticator required (the default) and e-mail on with a capturing sender.</summary>
    private WebApplicationFactory<Program> StrictWithEmail() =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Email:Enabled", "true");
            b.UseSetting("Email:BackgroundProcessing", "false");
            b.UseSetting("Email:Smtp:Host", "smtp.test.invalid");
            b.UseSetting("Email:Smtp:Username", "test-only-user");
            b.UseSetting("Email:Smtp:Password", "test-only-not-a-secret");
            b.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<IEmailSender>(_sender)));
        });

    private static async Task<string> PasswordStepAsync(HttpClient client, string email, string expectedNext)
    {
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, captchaToken = FakeTurnstileVerifier.ValidToken });
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        var body = await JsonAsync(login);
        body.GetProperty("next").GetString().ShouldBe(expectedNext);
        return body.GetProperty("stepToken").GetString()!;
    }

    private static async Task<(byte[] Secret, string AccessToken)> EnrolMfaAsync(WebApplicationFactory<Program> app, string email)
    {
        using var client = Client(app);
        var stepToken = await PasswordStepAsync(client, email, expectedNext: "EnrolMfa");
        using var setup = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/setup", new { stepToken });
        var secret = SecretFromUri((await JsonAsync(setup)).GetProperty("otpAuthUri").GetString()!);
        using var confirm = await client.PostAsJsonAsync("/api/v1/auth/activation/mfa/confirm", new { stepToken, code = Totp.ComputeCode(secret, Totp.TimeStep(DateTimeOffset.UtcNow)) });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
        return (secret, (await JsonAsync(confirm)).GetProperty("accessToken").GetString()!);
    }

    /// <summary>Password → "Lost your authenticator?" → e-mailed code; returns the step that sets up the new authenticator.</summary>
    private async Task<string> ResetByEmailCodeAsync(WebApplicationFactory<Program> app, HttpClient client, string email)
    {
        var mfaStep = await PasswordStepAsync(client, email, expectedNext: "Mfa");
        using var lost = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost", new { stepToken = mfaStep });
        lost.StatusCode.ShouldBe(HttpStatusCode.OK, await lost.Content.ReadAsStringAsync());
        var recoveryStep = (await JsonAsync(lost)).GetProperty("stepToken").GetString()!;
        await ProcessAsync(app);
        var code = CodeIn(_sender.For(email).Last(e => e.Subject == "Your SolvoSky Defender verification code"));
        using var verify = await client.PostAsJsonAsync("/api/v1/auth/mfa/lost/verify", new { stepToken = recoveryStep, code });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK, await verify.Content.ReadAsStringAsync());
        var next = await JsonAsync(verify);
        next.GetProperty("next").GetString().ShouldBe(nameof(SignInNextStep.EnrolMfa));
        return next.GetProperty("stepToken").GetString()!;
    }

    private static async Task ProcessAsync(WebApplicationFactory<Program> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<EmailOutboxWorker>().ProcessDueAsync(CancellationToken.None);
    }

    private static string CodeIn(OutgoingEmail email)
    {
        var match = CodeLine().Match(email.Text);
        match.Success.ShouldBeTrue("The e-mail must contain the code.");
        return match.Groups[1].Value;
    }

    [GeneratedRegex(@"^Verification code: (\d{6})$", RegexOptions.Multiline)]
    private static partial Regex CodeLine();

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

    /// <summary>Records e-mails instead of sending them.</summary>
    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly ConcurrentQueue<OutgoingEmail> _sent = new();

        public IReadOnlyList<OutgoingEmail> For(string address) =>
            _sent.Where(e => string.Equals(e.ToAddress, address, StringComparison.OrdinalIgnoreCase)).ToList();

        public Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
        {
            _sent.Enqueue(email);
            return Task.CompletedTask;
        }
    }
}
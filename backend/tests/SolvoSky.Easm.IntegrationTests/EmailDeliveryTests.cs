using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.IntegrationTests.Infrastructure;

using static SolvoSky.Easm.IntegrationTests.Infrastructure.TestAccounts;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>
/// Invitation e-mails against real PostgreSQL with a capturing sender instead of SMTP (docs/email.md):
/// the password never reaches the CPanel, the API response, the outbox or the audit log – only the e-mail.
/// </summary>
public sealed partial class EmailDeliveryTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private readonly CapturingEmailSender _sender = new();

    [Fact]
    public async Task Invite_EmailsThePasswordOnly_AndTheEmailedPasswordActivatesTheAccount()
    {
        await using var app = EmailOn();
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var (organizationId, _) = await CreateOrganizationWithoutAdminLoginAsync(superAdmin);
        var email = $"mail-{Guid.NewGuid():N}@example.com";

        using var invite = await superAdmin.PostAsJsonAsync("/api/v1/admin/users", new { organizationId, name = "Mail User", email, role = "Analyst" });
        invite.StatusCode.ShouldBe(HttpStatusCode.Created, await invite.Content.ReadAsStringAsync());
        var body = await JsonAsync(invite);
        body.GetProperty("emailQueued").GetBoolean().ShouldBeTrue();
        IsNullOrMissing(body, "temporaryPassword").ShouldBeTrue(); // never sent to the browser
        var userId = body.GetProperty("userId").GetGuid();

        // Queued only: no password exists yet.
        (await factory.WithDbAsync(db => db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId))).InvitationPasswordHash.ShouldBeNull();

        (await ProcessAsync(app)).ShouldBeGreaterThanOrEqualTo(1);

        var sent = _sender.For(email).ShouldHaveSingleItem();
        sent.Subject.ShouldBe("You're invited to SolvoSky Defender");
        sent.Text.ShouldContain("/login");
        var password = PasswordIn(sent);

        var message = await factory.WithDbAsync(db => db.EmailMessages.SingleAsync(m => m.UserId == userId));
        message.Status.ShouldBe(EmailStatus.Sent);
        message.Attempts.ShouldBe(1);

        using var client = Client(app);
        (await ActivateAsync(client, "/api/v1/auth/login", email, password)).ShouldNotBeNullOrWhiteSpace();

        // The password appears nowhere but in the e-mail.
        var audit = await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.TargetId == userId).Select(a => a.Summary).ToListAsync());
        audit.ShouldContain(s => s.Contains("e-mailed", StringComparison.Ordinal));
        audit.ShouldNotContain(s => s.Contains(password, StringComparison.Ordinal));

        using var list = await superAdmin.GetAsync($"/api/v1/admin/users?search={email}");
        var raw = await list.Content.ReadAsStringAsync();
        raw.ShouldNotContain(password);
        raw.ShouldContain("\"invitationEmailStatus\":\"Sent\"");
    }

    [Fact]
    public async Task Resend_RevokesTheOldPasswordAtOnce_AndOnlyTheNewEmailWorks()
    {
        await using var app = EmailOn();
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var (organizationId, _) = await CreateOrganizationWithoutAdminLoginAsync(superAdmin);
        var email = $"resend-{Guid.NewGuid():N}@example.com";
        using var invite = await superAdmin.PostAsJsonAsync("/api/v1/admin/users", new { organizationId, name = "Resend User", email, role = "Analyst" });
        var userId = (await JsonAsync(invite)).GetProperty("userId").GetGuid();
        await ProcessAsync(app);
        var first = PasswordIn(_sender.For(email).Single());

        using var resend = await superAdmin.PostAsync($"/api/v1/admin/users/{userId}/resend-invitation", null);
        resend.StatusCode.ShouldBe(HttpStatusCode.OK, await resend.Content.ReadAsStringAsync());
        IsNullOrMissing(await JsonAsync(resend), "temporaryPassword").ShouldBeTrue();

        using var client = Client(app);
        using var oldLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = first, captchaToken = FakeTurnstileVerifier.ValidToken });
        oldLogin.IsSuccessStatusCode.ShouldBeFalse(); // revoked before the new e-mail even exists

        await ProcessAsync(app);
        var second = _sender.For(email).Last();
        second.Subject.ShouldBe("Your new SolvoSky Defender sign-in details");
        var newPassword = PasswordIn(second);
        newPassword.ShouldNotBe(first);
        (await ActivateAsync(client, "/api/v1/auth/login", email, newPassword)).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task FailedDelivery_IsRetriedLater_AndASuspendedUsersEmailIsCancelled()
    {
        await using var app = EmailOn();
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var (organizationId, _) = await CreateOrganizationWithoutAdminLoginAsync(superAdmin);
        var email = $"fail-{Guid.NewGuid():N}@example.com";
        using var invite = await superAdmin.PostAsJsonAsync("/api/v1/admin/users", new { organizationId, name = "Fail User", email, role = "Analyst" });
        var userId = (await JsonAsync(invite)).GetProperty("userId").GetGuid();

        _sender.FailFor(email);
        await ProcessAsync(app);
        var message = await factory.WithDbAsync(db => db.EmailMessages.SingleAsync(m => m.UserId == userId));
        message.Status.ShouldBe(EmailStatus.Retrying);
        message.Attempts.ShouldBe(1);
        message.LastError.ShouldBe("smtp_test_failure");
        message.NextAttemptAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow); // back-off: not retried at once

        using var suspend = await superAdmin.PostAsync($"/api/v1/admin/users/{userId}/suspend", null);
        suspend.IsSuccessStatusCode.ShouldBeTrue(await suspend.Content.ReadAsStringAsync());
        await factory.WithDbAsync(db => db.EmailMessages.Where(m => m.Id == message.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.NextAttemptAt, DateTimeOffset.UtcNow.AddMinutes(-1))));

        await ProcessAsync(app);
        (await factory.WithDbAsync(db => db.EmailMessages.SingleAsync(m => m.Id == message.Id))).Status.ShouldBe(EmailStatus.Cancelled);
        _sender.For(email).ShouldBeEmpty();
    }

    [Fact]
    public async Task EmailOff_KeepsTheManualFlow()
    {
        await using var app = NoMfa(factory);
        using var superAdmin = Client(app, await SuperAdminTokenAsync(factory, app));
        var (organizationId, _) = await CreateOrganizationWithoutAdminLoginAsync(superAdmin);

        using var invite = await superAdmin.PostAsJsonAsync("/api/v1/admin/users", new { organizationId, name = "Manual", email = $"manual-{Guid.NewGuid():N}@example.com", role = "Analyst" });
        var body = await JsonAsync(invite);
        body.GetProperty("emailQueued").GetBoolean().ShouldBeFalse();
        body.GetProperty("temporaryPassword").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ForgotPassword_EmailsASingleUseLink_ThatEndsSessions_AndSetsTheNewPassword()
    {
        // An active Org Admin (activated without e-mail), then e-mail is switched on for the reset.
        await using var manual = NoMfa(factory);
        using var superAdminManual = Client(manual, await SuperAdminTokenAsync(factory, manual));
        var tenant = await CreateOrganizationAsync(manual, superAdminManual, ["assetscope"]);

        await using var app = EmailOn();
        using var anonymous = Client(app);
        using var forgot = await anonymous.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = tenant.AdminEmail, captchaToken = FakeTurnstileVerifier.ValidToken });
        forgot.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var answer = await forgot.Content.ReadAsStringAsync();

        await ProcessAsync(app);
        var sent = _sender.For(tenant.AdminEmail).ShouldHaveSingleItem();
        sent.Subject.ShouldBe("Reset your SolvoSky Defender password");
        var token = ResetTokenIn(sent);

        // Only the hash is stored.
        (await factory.WithDbAsync(db => db.PasswordResetTokens.AnyAsync(t => t.TokenHash == token))).ShouldBeFalse();

        const string newPassword = "amber-orchard-kite-58!";
        using var reset = await anonymous.PostAsJsonAsync("/api/v1/auth/password/reset", new { token, newPassword });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        // Every session ended; the old password stops working; the new one signs in.
        using var me = Client(app, tenant.AdminToken);
        (await me.GetAsync("/api/v1/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var oldLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = tenant.AdminEmail, password = Password, captchaToken = FakeTurnstileVerifier.ValidToken });
        oldLogin.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var newLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = tenant.AdminEmail, password = newPassword, captchaToken = FakeTurnstileVerifier.ValidToken });
        newLogin.StatusCode.ShouldBe(HttpStatusCode.OK, await newLogin.Content.ReadAsStringAsync());

        // The link works once.
        using var again = await anonymous.PostAsJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = "another-quiet-river-71!" });
        again.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(again)).GetProperty("code").GetString().ShouldBe("reset_link_invalid");

        // Unknown addresses get exactly the same answer (no account enumeration), and no e-mail.
        var unknownEmail = $"nobody-{Guid.NewGuid():N}@example.com";
        using var unknown = await anonymous.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = unknownEmail, captchaToken = FakeTurnstileVerifier.ValidToken });
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await unknown.Content.ReadAsStringAsync()).ShouldBe(answer);
        await ProcessAsync(app);
        _sender.For(unknownEmail).ShouldBeEmpty();

        // Nothing secret in the audit log.
        var audit = await factory.WithDbAsync(db => db.AuditEntries.Where(a => a.Action.StartsWith("user.password-reset")).Select(a => a.Summary).ToListAsync());
        audit.ShouldNotBeEmpty();
        audit.ShouldNotContain(s => s.Contains(token, StringComparison.Ordinal) || s.Contains(newPassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ForgotPassword_OnlyTheNewestLinkWorks_AndRequestsAreLimited()
    {
        await using var manual = NoMfa(factory);
        using var superAdminManual = Client(manual, await SuperAdminTokenAsync(factory, manual));
        var tenant = await CreateOrganizationAsync(manual, superAdminManual, ["assetscope"]);

        await using var app = EmailOn();
        using var anonymous = Client(app);
        async Task RequestAsync()
        {
            using var response = await anonymous.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = tenant.AdminEmail, captchaToken = FakeTurnstileVerifier.ValidToken });
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            await ProcessAsync(app);
        }

        await RequestAsync();
        await RequestAsync();
        var links = _sender.For(tenant.AdminEmail).Select(ResetTokenIn).ToList();
        links.Count.ShouldBe(2);

        using var first = await anonymous.PostAsJsonAsync("/api/v1/auth/password/reset", new { token = links[0], newPassword = "amber-orchard-kite-58!" });
        first.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity); // replaced by the newer link

        // At most 3 reset e-mails per hour: the 4th request is answered the same way but sends nothing.
        await RequestAsync();
        await RequestAsync();
        _sender.For(tenant.AdminEmail).Count.ShouldBe(ForgotPasswordHandler.MaxEmailsPerHour);
    }

    [Fact]
    public async Task ForgotPassword_RequiresTheCaptcha()
    {
        await using var app = EmailOn();
        using var anonymous = Client(app);
        using var response = await anonymous.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = "ana@example.com", captchaToken = "wrong" });
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void Settings_RefuseUnsafeSmtpOutsideDevelopment()
    {
        var unencrypted = new EmailOptions { Enabled = true, Smtp = { Host = "smtp.example.com", Security = SmtpSecurity.None, Username = "u", Password = "p" } };
        EmailOptions.Validate(unencrypted, isDevelopment: false).ShouldNotBeNull();
        EmailOptions.Validate(unencrypted, isDevelopment: true).ShouldBeNull();

        var noCredentials = new EmailOptions { Enabled = true, Smtp = { Host = "smtp.example.com" } };
        EmailOptions.Validate(noCredentials, isDevelopment: false).ShouldNotBeNull();

        var badFrom = new EmailOptions { Enabled = true, FromAddress = "a@b.com\r\nBcc: x@y.com", Smtp = { Host = "h", Username = "u", Password = "p" } };
        EmailOptions.Validate(badFrom, isDevelopment: false).ShouldNotBeNull();

        EmailOptions.Validate(new EmailOptions(), isDevelopment: false).ShouldBeNull(); // off = nothing required
    }

    private WebApplicationFactory<Program> EmailOn() =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Auth:RequireMfa", "false");
            b.UseSetting("Email:Enabled", "true");
            b.UseSetting("Email:BackgroundProcessing", "false"); // the test runs the sender step by step
            b.UseSetting("Email:Smtp:Host", "smtp.test.invalid");
            b.UseSetting("Email:Smtp:Username", "test-only-user");
            b.UseSetting("Email:Smtp:Password", "test-only-not-a-secret");
            b.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<IEmailSender>(_sender)));
        });

    private static async Task<int> ProcessAsync(WebApplicationFactory<Program> app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EmailOutboxWorker>().ProcessDueAsync(CancellationToken.None);
    }

    /// <summary>An organisation whose first admin is invited but not signed in (the e-mail is not needed here).</summary>
    private static async Task<(Guid Id, string Domain)> CreateOrganizationWithoutAdminLoginAsync(HttpClient superAdmin)
    {
        var domain = $"{Guid.NewGuid():N}.example.com";
        using var response = await superAdmin.PostAsJsonAsync("/api/v1/admin/organizations", new
        {
            name = $"Mail Tenant {Guid.NewGuid():N}",
            plan = "Professional",
            term = "OneYear",
            startsOn = Today,
            amount = 1000m,
            modules = new[] { "assetscope" },
            identifiers = new[] { new { type = "domain", value = domain } },
            firstAdmin = new { name = "Org Admin", email = $"first-{Guid.NewGuid():N}@example.com" },
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return ((await JsonAsync(response)).GetProperty("id").GetGuid(), domain);
    }

    private static bool IsNullOrMissing(JsonElement body, string property) =>
        !body.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null;

    private static string PasswordIn(OutgoingEmail email)
    {
        var match = TemporaryPasswordLine().Match(email.Text);
        match.Success.ShouldBeTrue("The e-mail must contain the temporary password.");
        return match.Groups[1].Value;
    }

    private static string ResetTokenIn(OutgoingEmail email)
    {
        var match = ResetLinkLine().Match(email.Text);
        match.Success.ShouldBeTrue("The e-mail must contain the reset link.");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    [GeneratedRegex(@"^Reset link: \S+#token=(\S+)$", RegexOptions.Multiline)]
    private static partial Regex ResetLinkLine();

    [GeneratedRegex(@"^Temporary password: (\S+)$", RegexOptions.Multiline)]
    private static partial Regex TemporaryPasswordLine();

    /// <summary>Records e-mails instead of sending them; can simulate a failing SMTP server per recipient.</summary>
    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly ConcurrentQueue<OutgoingEmail> _sent = new();
        private readonly ConcurrentDictionary<string, bool> _failing = new(StringComparer.OrdinalIgnoreCase);

        public void FailFor(string address) => _failing[address] = true;

        public IReadOnlyList<OutgoingEmail> For(string address) =>
            _sent.Where(e => string.Equals(e.ToAddress, address, StringComparison.OrdinalIgnoreCase)).ToList();

        public Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
        {
            if (_failing.ContainsKey(email.ToAddress))
            {
                throw new EmailDeliveryException("smtp_test_failure");
            }

            _sent.Enqueue(email);
            return Task.CompletedTask;
        }
    }
}

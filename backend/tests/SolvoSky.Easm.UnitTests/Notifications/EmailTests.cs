using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.UnitTests.Notifications;

public sealed class InvitationEmailTests
{
    private static readonly DateTimeOffset Expires = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);

    private static InvitationEmailModel Model(string name = "Priya", string organization = "Acme", EmailKind kind = EmailKind.Invitation) =>
        new(kind, name, "priya@example.com", organization, "Analyst", new Uri("https://easm.solvosky.in/login"), "TEST-ONLY-pw", Expires, null);

    [Fact]
    public void Render_HtmlEncodesEveryValue_SoNamesCannotInjectMarkupOrLinks()
    {
        var email = InvitationEmail.Render(Model(name: "<script>alert(1)</script>", organization: "<a href=\"https://evil.example\">x</a>"));

        email.Html.ShouldNotContain("<script>");
        email.Html.ShouldNotContain("https://evil.example\"");
        email.Html.ShouldContain("&lt;script&gt;");
        email.Html.ShouldContain("href=\"https://easm.solvosky.in/login\""); // the only link
        email.Html.Split("href=\"").Length.ShouldBe(2); // encoded attributes read href=&quot; and are inert
        email.Html.ShouldNotContain("<img");
    }

    [Fact]
    public void Render_FixedSubjects_WithOptionalTag_AndBothParts()
    {
        var invite = InvitationEmail.Render(Model());
        invite.Subject.ShouldBe("You're invited to SolvoSky Defender");
        invite.ToAddress.ShouldBe("priya@example.com");
        invite.Text.ShouldContain("Temporary password: TEST-ONLY-pw");
        invite.Text.ShouldContain("1 Dec 2026, 12:00 PM IST"); // shown in India time
        invite.Html.ShouldContain("TEST-ONLY-pw");

        var resend = InvitationEmail.Render(Model(kind: EmailKind.CredentialResend) with { SubjectTag = "[QA]" });
        resend.Subject.ShouldBe("[QA] Your new SolvoSky Defender sign-in details");
        resend.Text.ShouldContain("no longer works");
    }

    [Fact]
    public void Render_RefusesNonHttpLinks()
    {
        Should.Throw<ArgumentException>(() => InvitationEmail.Render(Model() with { LoginUrl = new Uri("javascript:alert(1)") }));
    }
}

public sealed class EmailMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FailedAttempts_BackOff_ThenGiveUpAfterFive()
    {
        var message = EmailMessage.Queue(EmailKind.Invitation, Guid.NewGuid(), null, Now);
        var expectedDelays = new[] { 1, 5, 15, 60 };

        for (var attempt = 1; attempt <= EmailMessage.MaxAttempts; attempt++)
        {
            message.StartAttempt(Now, TimeSpan.FromMinutes(2));
            message.MarkAttemptFailed("smtp_timeout", Now);
            if (attempt < EmailMessage.MaxAttempts)
            {
                message.Status.ShouldBe(EmailStatus.Retrying);
                message.NextAttemptAt.ShouldBe(Now.AddMinutes(expectedDelays[attempt - 1]));
            }
        }

        message.Status.ShouldBe(EmailStatus.Failed);
        message.IsOpen.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => message.StartAttempt(Now, TimeSpan.FromMinutes(2)));
    }

    [Fact]
    public void Errors_AreShortAndCancelOnlyAffectsOpenMessages()
    {
        var message = EmailMessage.Queue(EmailKind.Invitation, Guid.NewGuid(), null, Now);
        message.StartAttempt(Now, TimeSpan.FromMinutes(2));
        message.MarkAttemptFailed(new string('x', 500), Now);
        message.LastError!.Length.ShouldBe(EmailMessage.ErrorMaxLength);

        message.StartAttempt(Now, TimeSpan.FromMinutes(2));
        message.MarkSent(Now);
        message.Cancel("too_late");
        message.Status.ShouldBe(EmailStatus.Sent);
        message.LastError.ShouldBeNull();
    }

    [Fact]
    public void Queue_RequiresARecipient()
    {
        Should.Throw<ArgumentException>(() => EmailMessage.Queue(EmailKind.Invitation, Guid.Empty, null, Now));
    }
}

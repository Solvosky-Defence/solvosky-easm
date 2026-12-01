using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class UserMfaResetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static User ActiveUserWithMfa()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("ana@example.com"), "Ana");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));
        user.StartActivation();
        user.SetPassword("password-hash", Now);
        user.BeginMfaEnrolment("secret");
        user.CompleteActivation(42, Now);
        return user;
    }

    [Fact]
    public void Reset_RemovesTheAuthenticator_EndsSessions_AndRequiresANewOneNextTime()
    {
        var user = ActiveUserWithMfa();
        var stamp = user.SecurityStamp;

        user.ResetMfa();

        user.HasMfa.ShouldBeFalse();
        user.MfaSecretProtected.ShouldBeNull();
        user.LastTotpTimeStep.ShouldBeNull();
        user.SecurityStamp.ShouldNotBe(stamp); // every session and step token ends
        user.Status.ShouldBe(UserStatus.Active);
        user.PasswordHash.ShouldBe("password-hash"); // the password stays
        user.CanEnrolMfa.ShouldBeTrue(); // next sign-in: set up a new authenticator
    }

    [Fact]
    public void Reset_OnlyForActiveAccountsWithAnAuthenticator()
    {
        var invited = User.InviteSuperAdmin(EmailAddress.Create("new@example.com"), "New");
        Should.Throw<InvalidOperationException>(invited.ResetMfa);

        var user = ActiveUserWithMfa();
        user.ResetMfa();
        Should.Throw<InvalidOperationException>(user.ResetMfa); // nothing left to reset

        var disabled = ActiveUserWithMfa();
        disabled.Disable(Now);
        Should.Throw<InvalidOperationException>(disabled.ResetMfa);
    }
}

public sealed class MfaResetEmailTests
{
    [Fact]
    public void Render_WarnsTheUser_HasOnlyTheLoginLink_AndEncodesNames()
    {
        var email = MfaResetEmail.Render(new MfaResetEmailModel(
            "<b>x</b>",
            "ana@example.com",
            "<a href=\"https://evil.example\">y</a>",
            new Uri("https://easm.solvosky.in/login"),
            new DateTimeOffset(2026, 12, 1, 6, 30, 0, TimeSpan.Zero),
            "[QA]"));

        email.Subject.ShouldBe("[QA] Your SolvoSky Defender two-step verification was reset");
        email.Html.Split("href=\"").Length.ShouldBe(2);
        email.Html.ShouldContain("href=\"https://easm.solvosky.in/login\"");
        email.Html.ShouldNotContain("<b>x</b>");
        email.Text.ShouldContain("1 Dec 2026, 12:00 PM IST");
        email.Text.ShouldContain("someone may be trying to take over your account");
    }
}
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class PasswordResetTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);
    private static readonly string Hash = new('a', PasswordResetToken.HashLength);

    [Fact]
    public void Token_IsUsableFor30MinutesAndOnlyOnce()
    {
        var token = PasswordResetToken.Issue(Guid.NewGuid(), Hash, Now);

        token.ExpiresAt.ShouldBe(Now.AddMinutes(30));
        token.IsUsable(Now.AddMinutes(29)).ShouldBeTrue();
        token.IsUsable(Now.AddMinutes(30)).ShouldBeFalse();

        token.MarkUsed(Now.AddMinutes(1));
        token.IsUsable(Now.AddMinutes(2)).ShouldBeFalse();
        token.MarkUsed(Now.AddMinutes(5));
        token.UsedAt.ShouldBe(Now.AddMinutes(1)); // first use is kept
    }

    [Fact]
    public void Token_RequiresAUserAndASha256Hash()
    {
        Should.Throw<ArgumentException>(() => PasswordResetToken.Issue(Guid.Empty, Hash, Now));
        Should.Throw<ArgumentException>(() => PasswordResetToken.Issue(Guid.NewGuid(), "plain-token", Now));
    }
}

public sealed class PasswordResetEmailTests
{
    private static PasswordResetEmailModel Model(string name = "Priya", string organization = "Acme") =>
        new(name, "priya@example.com", organization, new Uri("https://easm.solvosky.in/reset-password#token=TEST-ONLY-token"),
            new DateTimeOffset(2026, 12, 1, 6, 30, 0, TimeSpan.Zero), null);

    [Fact]
    public void Render_HasOneLink_TheResetLink_AndEncodesNames()
    {
        var email = PasswordResetEmail.Render(Model(name: "<b>x</b>", organization: "<a href=\"https://evil.example\">y</a>"));

        email.Subject.ShouldBe("Reset your SolvoSky Defender password");
        email.Html.Split("href=\"").Length.ShouldBe(2);
        email.Html.ShouldContain("href=\"https://easm.solvosky.in/reset-password#token=TEST-ONLY-token\"");
        email.Html.ShouldNotContain("<b>x</b>");
        email.Html.ShouldNotContain("<img");
        email.Text.ShouldContain("Reset link: https://easm.solvosky.in/reset-password#token=TEST-ONLY-token");
        email.Text.ShouldContain("1 Dec 2026, 12:00 PM IST");
    }

    [Fact]
    public void Render_RefusesNonHttpLinks()
    {
        Should.Throw<ArgumentException>(() => PasswordResetEmail.Render(Model() with { ResetUrl = new Uri("javascript:alert(1)") }));
    }
}

public sealed class UserPasswordResetTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static User ActiveUser()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("ana@example.com"), "Ana");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));
        user.StartActivation();
        user.SetPassword("old-hash", Now);
        user.BeginMfaEnrolment("secret");
        user.CompleteActivation(42, Now);
        return user;
    }

    [Fact]
    public void Reset_ReplacesThePassword_EndsSessions_LiftsTheBlock_KeepsMfa()
    {
        var user = ActiveUser();
        for (var i = 0; i < User.MaxFailedSignIns; i++)
        {
            user.RegisterFailedSignIn(Now);
        }

        user.IsSignInBlocked(Now).ShouldBeTrue();
        var stamp = user.SecurityStamp;

        user.ResetPassword("new-hash", Now.AddMinutes(1));

        user.PasswordHash.ShouldBe("new-hash");
        user.PasswordChangedAt.ShouldBe(Now.AddMinutes(1));
        user.SecurityStamp.ShouldNotBe(stamp); // every session and step token ends
        user.IsSignInBlocked(Now.AddMinutes(1)).ShouldBeFalse();
        user.HasMfa.ShouldBeTrue(); // the next sign-in still needs the authenticator
        user.Status.ShouldBe(UserStatus.Active);
    }

    [Fact]
    public void Reset_OnlyForActiveAccounts()
    {
        var invited = User.InviteSuperAdmin(EmailAddress.Create("new@example.com"), "New");
        Should.Throw<InvalidOperationException>(() => invited.ResetPassword("hash", Now));

        var disabled = ActiveUser();
        disabled.Disable(Now);
        Should.Throw<InvalidOperationException>(() => disabled.ResetPassword("hash", Now));
    }
}

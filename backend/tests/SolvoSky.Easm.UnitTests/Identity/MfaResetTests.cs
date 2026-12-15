using SolvoSky.Easm.Application.Authentication;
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

        user.ResetMfa(Now);

        user.HasMfa.ShouldBeFalse();
        user.MfaSecretProtected.ShouldBeNull();
        user.LastTotpTimeStep.ShouldBeNull();
        user.SecurityStamp.ShouldNotBe(stamp); // every session and step token ends
        user.Status.ShouldBe(UserStatus.Active);
        user.PasswordHash.ShouldBe("password-hash"); // the password stays
        user.CanEnrolMfa.ShouldBeTrue();
        user.AwaitsNewAuthenticator.ShouldBeTrue(); // only the step after the e-mailed code may set up the new one
        user.MfaResetAt.ShouldBe(Now);
    }

    [Fact]
    public void ConfirmingTheNewAuthenticator_EndsTheWaitingState()
    {
        var user = ActiveUserWithMfa();
        user.ResetMfa(Now);

        user.BeginMfaEnrolment("new-secret");
        user.AwaitsNewAuthenticator.ShouldBeTrue(); // set up, not confirmed yet
        user.CompleteActivation(99, Now);

        user.AwaitsNewAuthenticator.ShouldBeFalse();
        user.MfaResetAt.ShouldBeNull();
        user.HasMfa.ShouldBeTrue();
    }

    [Fact]
    public void AnUnfinishedReset_CanBeRepeated_SoTheOwnerIsNeverStuck()
    {
        var user = ActiveUserWithMfa();
        user.ResetMfa(Now);
        var stamp = user.SecurityStamp;

        user.ResetMfa(Now.AddHours(1)); // the owner proved the e-mail again after abandoning the set-up

        user.SecurityStamp.ShouldNotBe(stamp); // the earlier set-up step ends
        user.MfaResetAt.ShouldBe(Now.AddHours(1));
    }

    [Fact]
    public void AnEmailPasswordReset_BlocksTheEmailAuthenticatorReset_ForSevenDays()
    {
        var user = ActiveUserWithMfa();
        user.IsInMfaRecoveryCooldown(Now).ShouldBeFalse();

        user.ResetPassword("new-hash", Now);

        user.PasswordResetAt.ShouldBe(Now);
        user.IsInMfaRecoveryCooldown(Now.AddDays(6)).ShouldBeTrue();
        user.IsInMfaRecoveryCooldown(Now.AddDays(7)).ShouldBeFalse();
        User.MfaRecoveryCooldown.ShouldBe(TimeSpan.FromDays(7));
    }

    [Fact]
    public void AChangedPassword_IsNotAReset_AndDoesNotBlockRecovery()
    {
        var user = ActiveUserWithMfa(); // chose a password during activation

        user.SetPassword("changed-hash", Now);

        user.PasswordResetAt.ShouldBeNull();
        user.IsInMfaRecoveryCooldown(Now).ShouldBeFalse();
    }

    [Fact]
    public void Reset_OnlyForActiveAccountsWithAnAuthenticator()
    {
        var invited = User.InviteSuperAdmin(EmailAddress.Create("new@example.com"), "New");
        Should.Throw<InvalidOperationException>(() => invited.ResetMfa(Now));

        var disabled = ActiveUserWithMfa();
        disabled.Disable(Now);
        Should.Throw<InvalidOperationException>(() => disabled.ResetMfa(Now));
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

public sealed class EmailOtpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Code_LastsTenMinutes_AllowsFiveTries_AndWorksOnce()
    {
        var otp = EmailOtp.Issue(UserId, EmailOtpCodes.Hash(UserId, "123456"), Now);

        otp.IsUsable(Now.AddMinutes(9)).ShouldBeTrue();
        otp.IsUsable(Now.AddMinutes(10)).ShouldBeFalse();

        for (var i = 0; i < EmailOtp.MaxAttempts; i++)
        {
            otp.RegisterFailedAttempt();
        }

        otp.IsUsable(Now).ShouldBeFalse();

        var fresh = EmailOtp.Issue(UserId, EmailOtpCodes.Hash(UserId, "123456"), Now);
        fresh.MarkUsed(Now);
        fresh.IsUsable(Now).ShouldBeFalse();
    }

    [Fact]
    public void Codes_AreSixDigits_HashedPerUser_AndAddressesAreMasked()
    {
        EmailOtpCodes.Generate().ShouldMatch(@"^\d{6}$");
        EmailOtpCodes.Hash(UserId, "123456").ShouldNotBe(EmailOtpCodes.Hash(Guid.NewGuid(), "123456"));
        EmailOtpCodes.Hash(UserId, "123456").ShouldNotContain("123456");
        EmailOtpCodes.Mask("prajapati@gmail.com").ShouldBe("pr*******@gmail.com");
        EmailOtpCodes.Mask("ab@x.io").ShouldBe("ab***@x.io");
    }

    [Fact]
    public void CodeEmail_HasNoLink_AndShowsTheCode()
    {
        var email = MfaCodeEmail.Render(new MfaCodeEmailModel(
            "<b>x</b>", "ana@example.com", "123456", new DateTimeOffset(2026, 12, 1, 6, 40, 0, TimeSpan.Zero), null));

        email.Subject.ShouldBe("Your SolvoSky Defender verification code");
        email.Html.ShouldNotContain("href=\"");
        email.Html.ShouldContain("123 456");
        email.Html.ShouldNotContain("<b>x</b>");
        email.Text.ShouldContain("Verification code: 123456");
        email.Text.ShouldContain("12:10 PM IST");
        Should.Throw<ArgumentException>(() => MfaCodeEmail.Render(new MfaCodeEmailModel("x", "a@b.io", "12ab56", DateTimeOffset.UtcNow, null)));
    }
}

public sealed class UserMfaReprotectTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Reprotect_KeepsTheAuthenticator_AndTheSessions()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("ana@example.com"), "Ana");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));
        user.StartActivation();
        user.SetPassword("password-hash", Now);
        user.BeginMfaEnrolment("secret-old-key");
        user.CompleteActivation(42, Now);
        var stamp = user.SecurityStamp;

        user.ReprotectMfaSecret("secret-new-key");

        user.MfaSecretProtected.ShouldBe("secret-new-key");
        user.HasMfa.ShouldBeTrue();
        user.LastTotpTimeStep.ShouldBe(42L); // replay protection unchanged
        user.SecurityStamp.ShouldBe(stamp); // nobody is signed out
    }

    [Fact]
    public void Reprotect_OnlyForAnExistingAuthenticator()
    {
        var invited = User.InviteSuperAdmin(EmailAddress.Create("new@example.com"), "New");

        Should.Throw<InvalidOperationException>(() => invited.ReprotectMfaSecret("secret"));
    }
}
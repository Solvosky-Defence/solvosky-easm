using System.Text;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.UnitTests.Identity;

public sealed class TotpTests
{
    // RFC 6238 Appendix B (SHA-1): secret "12345678901234567890"; last 6 digits of the 8-digit reference codes.
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    public void ComputeCode_MatchesRfc6238Vectors(long unixSeconds, string expected)
    {
        var step = Totp.TimeStep(DateTimeOffset.FromUnixTimeSeconds(unixSeconds));

        Totp.ComputeCode(RfcSecret, step).ShouldBe(expected);
    }

    [Fact]
    public void TryVerify_AcceptsCurrentAndAdjacentStepsOnly()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var step = Totp.TimeStep(now);

        Totp.TryVerify(RfcSecret, Totp.ComputeCode(RfcSecret, step), now, out var matched).ShouldBeTrue();
        matched.ShouldBe(step);
        Totp.TryVerify(RfcSecret, Totp.ComputeCode(RfcSecret, step + 1), now, out _).ShouldBeTrue();
        Totp.TryVerify(RfcSecret, Totp.ComputeCode(RfcSecret, step - 2), now, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    public void TryVerify_RejectsMalformedCodes(string? code)
    {
        Totp.TryVerify(RfcSecret, code, DateTimeOffset.UtcNow, out _).ShouldBeFalse();
    }

    [Fact]
    public void BuildUri_ContainsIssuerAndBase32Secret()
    {
        var uri = Totp.BuildUri("SolvoSky Defender", "admin@example.com", Encoding.ASCII.GetBytes("foobar"));

        uri.ShouldStartWith("otpauth://totp/SolvoSky%20Defender:admin%40example.com?");
        uri.ShouldContain("secret=MZXW6YTBOI");
        uri.ShouldContain("digits=6");
        uri.ShouldContain("period=30");
    }
}

public sealed class Base32Tests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Encode_MatchesRfc4648(string input, string expected)
    {
        Base32.Encode(Encoding.ASCII.GetBytes(input)).ShouldBe(expected);
    }
}

public sealed class SecureTokenTests
{
    [Fact]
    public void NewToken_IsUrlSafeAndUnique()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => SecureTokens.NewToken()).ToList();

        tokens.Distinct().Count().ShouldBe(100);
        tokens.ShouldAllBe(t => t.Length == 43 && !t.Contains('+') && !t.Contains('/') && !t.Contains('='));
    }

    [Fact]
    public void RecoveryCodes_AreFormattedAndHashedIndependentOfFormatting()
    {
        var codes = RecoveryCodes.Generate();

        codes.Count.ShouldBe(RecoveryCodes.Count);
        codes.ShouldAllBe(c => c.Length == 19 && c[4] == '-' && c[9] == '-' && c[14] == '-');
        RecoveryCodes.Hash(codes[0].ToLowerInvariant().Replace("-", " ")).ShouldBe(RecoveryCodes.Hash(codes[0]));
    }
}

public sealed class UserSignInRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 6, 0, 0, TimeSpan.Zero);

    private static User ActiveUser()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));
        user.StartActivation();
        user.SetPassword("password-hash", Now);
        user.BeginMfaEnrolment("protected-secret");
        user.CompleteActivation(100, Now);
        return user;
    }

    [Fact]
    public void ActivationWithoutMfa_EndsActive_AndTheAuthenticatorCanBeAddedLater()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));
        user.StartActivation();
        Should.Throw<InvalidOperationException>(user.ActivateWithoutMfa); // own password first

        user.SetPassword("password-hash", Now);
        user.ActivateWithoutMfa();

        user.Status.ShouldBe(UserStatus.Active);
        user.HasMfa.ShouldBeFalse();
        user.CanEnrolMfa.ShouldBeTrue();

        user.BeginMfaEnrolment("secret");
        user.CompleteActivation(7, Now);
        user.HasMfa.ShouldBeTrue();
        user.CanEnrolMfa.ShouldBeFalse(); // a confirmed authenticator is never silently replaced
        Should.Throw<InvalidOperationException>(() => user.BeginMfaEnrolment("other-secret"));
    }

    [Fact]
    public void Activation_MovesThroughTheStatesAndConsumesTheTemporaryPassword()
    {
        var user = User.InviteSuperAdmin(EmailAddress.Create("admin@example.com"), "Admin");
        user.IssueInvitation("temp-hash", Now, TimeSpan.FromHours(24));

        user.StartActivation();
        user.Status.ShouldBe(UserStatus.SetupPending);
        user.HasValidInvitation(Now).ShouldBeTrue(); // still usable until an own password is chosen

        var stamp = user.SecurityStamp;
        user.StartActivation(); // an interrupted first sign-in can be restarted
        user.SecurityStamp.ShouldNotBe(stamp);

        Should.Throw<InvalidOperationException>(() => user.BeginMfaEnrolment("secret")); // password first
        user.SetPassword("password-hash", Now);
        user.InvitationPasswordHash.ShouldBeNull(); // temporary password consumed
        user.HasValidInvitation(Now).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(user.StartActivation);
        user.BeginMfaEnrolment("secret");
        user.CompleteActivation(42, Now);

        user.Status.ShouldBe(UserStatus.Active);
        user.MfaEnabledAt.ShouldBe(Now);
    }

    [Fact]
    public void FifthFailure_BlocksTemporarily_NotPermanently()
    {
        var user = ActiveUser();

        for (var i = 0; i < User.MaxFailedSignIns - 1; i++)
        {
            user.RegisterFailedSignIn(Now);
        }

        user.IsSignInBlocked(Now).ShouldBeFalse();
        user.RegisterFailedSignIn(Now);

        user.IsSignInBlocked(Now).ShouldBeTrue();
        user.IsSignInBlocked(Now.Add(User.SignInBlockDuration)).ShouldBeFalse();
    }

    [Fact]
    public void TotpStep_IsAcceptedOnlyOnce()
    {
        var user = ActiveUser();

        user.TryAcceptTotpStep(100).ShouldBeFalse(); // used during activation
        user.TryAcceptTotpStep(99).ShouldBeFalse();
        user.TryAcceptTotpStep(101).ShouldBeTrue();
        user.TryAcceptTotpStep(101).ShouldBeFalse();
    }

    [Fact]
    public void Session_EndsWhenIdleRevokedOrExpired()
    {
        var session = UserSession.Start(Guid.NewGuid(), LoginSurface.CPanel, "stamp", Now, TimeSpan.FromDays(7), TimeSpan.FromMinutes(15), "203.0.113.1", "test");

        session.IsActive(Now.AddMinutes(14)).ShouldBeTrue();
        session.IsActive(Now.AddMinutes(16)).ShouldBeFalse(); // idle

        session.Touch(Now.AddMinutes(14));
        session.IsActive(Now.AddMinutes(28)).ShouldBeTrue();
        session.IsActive(Now.AddDays(8)).ShouldBeFalse(); // absolute

        session.Revoke(Now.AddMinutes(20), "sign_out");
        session.IsActive(Now.AddMinutes(21)).ShouldBeFalse();
    }
}
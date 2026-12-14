using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Authentication;

// Self-service "Lost your authenticator?" (product decision 2026-12-01, replaces the administrator reset):
// password accepted → one-time code to the account's e-mail → new authenticator set up at once.
// Customer accounts only; Super Admins are recovered by the platform operator.
// Security audit 2026-12-14: not within 7 days of an e-mail password reset (the mailbox alone must never replace both
// factors), and only the step issued after the code may set up the new authenticator (never the password alone).

/// <summary>Hash of an e-mailed one-time code, bound to the user so equal codes of different users differ.</summary>
public static class EmailOtpCodes
{
    public const int Digits = 6;

    public static string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    public static string Hash(Guid userId, string code) => SecureTokens.Hash($"email-otp:{userId:N}:{code}");

    /// <summary>"pr*****@gmail.com" – enough for the person to recognise the address, not to read it.</summary>
    public static string Mask(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        var at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0)
        {
            return "your email address";
        }

        var visible = Math.Min(2, at);
        return email[..visible] + new string('*', Math.Max(3, at - visible)) + email[at..];
    }
}

/// <summary>Where the code was sent and how long the code step stays open.</summary>
public sealed record LostAuthenticatorChallenge(string StepToken, string MaskedEmail, DateTimeOffset ExpiresAt);

/// <summary>
/// Sends a one-time code to the account's e-mail. Needs a valid "enter your code" step (the password was just
/// accepted) or a running recovery step (resend). At most 3 codes per account per hour.
/// </summary>
public sealed partial class RequestLostAuthenticatorCodeHandler(
    SignInService signIn,
    IAuthStore store,
    IEmailOutbox outbox,
    ILogger<RequestLostAuthenticatorCodeHandler> logger)
{
    public const int MaxCodesPerHour = 3;

    public async Task<LostAuthenticatorChallenge> HandleAsync(string? stepToken, CancellationToken cancellationToken)
    {
        var (user, surface) = await signIn.ReadStepAsync(stepToken, [StepPurpose.MfaChallenge, StepPurpose.MfaRecovery], cancellationToken);
        LostAuthenticatorRules.EnsureEligible(user, surface, signIn.Now);

        if (!outbox.Enabled)
        {
            throw new BusinessRuleException(
                "email_unavailable",
                "Email not available",
                "We cannot send email right now. Contact your administrator.");
        }

        var now = signIn.Now;
        if (await outbox.CountQueuedSinceAsync(user.Id, now.AddHours(-1), cancellationToken) >= MaxCodesPerHour)
        {
            throw new BusinessRuleException(
                "too_many_codes",
                "Too many codes",
                "Too many codes were requested. Wait an hour and try again, or contact your administrator.");
        }

        outbox.Queue(EmailKind.MfaEmailCode, user.Id, user.OrganizationId);
        store.AddAudit(AuditEntry.Record(
            now, user.Id, user.OrganizationId, "user.mfa-email-code-requested", $"Lost authenticator: code requested for {user.Email}", "user", user.Id));
        await store.SaveChangesAsync(cancellationToken);
        LogRequested(logger, user.Id);

        var step = signIn.IssueRecoveryStep(user, surface);
        return new LostAuthenticatorChallenge(step.StepToken, EmailOtpCodes.Mask(user.Email), step.ExpiresAt);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Lost-authenticator code requested by user {UserId}")]
    private static partial void LogRequested(ILogger logger, Guid userId);
}

public sealed record VerifyLostAuthenticatorCodeCommand(string? StepToken, string? Code);

/// <summary>
/// Checks the e-mailed code. Correct: the old authenticator and unused recovery codes are removed, every session
/// ends, the user is told by e-mail and continues straight to setting up the new authenticator. Wrong: counts against
/// the code (5 tries) and the account's sign-in throttle.
/// </summary>
public sealed partial class VerifyLostAuthenticatorCodeHandler(
    SignInService signIn,
    IAuthStore store,
    IEmailOutbox outbox,
    ILogger<VerifyLostAuthenticatorCodeHandler> logger)
{
    public async Task<SignInStepResult> HandleAsync(VerifyLostAuthenticatorCodeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (user, surface) = await signIn.ReadStepAsync(command.StepToken, StepPurpose.MfaRecovery, cancellationToken);
        var now = signIn.Now;
        LostAuthenticatorRules.EnsureEligible(user, surface, now);

        var otp = await store.FindLatestEmailOtpAsync(user.Id, cancellationToken);
        if (otp is null || !otp.IsUsable(now))
        {
            throw new BusinessRuleException("code_expired", "Code expired", "This code has expired or was replaced. Request a new code.");
        }

        var code = new string((command.Code ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        var expected = Encoding.ASCII.GetBytes(otp.CodeHash);
        var actual = Encoding.ASCII.GetBytes(code.Length == EmailOtpCodes.Digits ? EmailOtpCodes.Hash(user.Id, code) : new string('0', EmailOtp.HashLength));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            otp.RegisterFailedAttempt();
            user.RegisterFailedSignIn(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFailedException("invalid_code", "The code is not correct. Check the latest email and try again.");
        }

        otp.MarkUsed(now);
        user.ResetMfa(now); // new security stamp: every session and older step token ends
        await store.ReplaceRecoveryCodesAsync(user.Id, [], cancellationToken);
        if (outbox.Enabled)
        {
            outbox.Queue(EmailKind.MfaReset, user.Id, user.OrganizationId);
        }

        store.AddAudit(AuditEntry.Record(
            now, user.Id, user.OrganizationId, "user.mfa-self-reset", $"Lost authenticator: reset by e-mail code for {user.Email} (sessions ended)", "user", user.Id));
        var next = signIn.IssueNewAuthenticatorStep(user, surface); // the only step that may set up the new one
        await store.SaveChangesAsync(cancellationToken);

        LogReset(logger, user.Id);
        return next;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} reset their authenticator with an e-mailed code")]
    private static partial void LogReset(ILogger logger, Guid userId);
}

internal static class LostAuthenticatorRules
{
    public static void EnsureEligible(User user, LoginSurface surface, DateTimeOffset now)
    {
        if (surface != LoginSurface.Customer || user.IsSuperAdmin)
        {
            throw new BusinessRuleException(
                "not_available",
                "Not available",
                "Super Admin authenticators are reset by the platform operator.");
        }

        if (user.Status != UserStatus.Active || !(user.HasMfa || user.AwaitsNewAuthenticator))
        {
            throw AuthenticationFailedException.StepExpired();
        }

        if (user.IsInMfaRecoveryCooldown(now))
        {
            throw new BusinessRuleException(
                "recently_reset",
                "Not available right now",
                "For your safety, your authenticator cannot be reset by email within 7 days of a password reset. Sign in with one of your recovery codes, or contact SolvoSky support.");
        }
    }
}
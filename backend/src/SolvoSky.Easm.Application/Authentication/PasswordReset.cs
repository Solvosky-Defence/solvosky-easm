using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Authentication;

public sealed record ForgotPasswordCommand(string? Email, string? CaptchaToken, ClientInfo Client);

/// <summary>
/// "Forgot password" (spec 3, FR-AUTH-07, SEC-AUTH-09). Always answers the same way – it never reveals whether the
/// e-mail exists, is active or was throttled (threat T13). For an active customer account it queues a reset e-mail;
/// the single-use link itself is created by the e-mail sender at sending time and only its hash is stored.
/// Super Admin passwords are reset by the operator, not by e-mail (CPanel has no "Forgot password").
/// </summary>
public sealed partial class ForgotPasswordHandler(
    IAuthStore store,
    IEmailOutbox outbox,
    ITurnstileVerifier turnstile,
    IClock clock,
    ILogger<ForgotPasswordHandler> logger)
{
    public const string CaptchaAction = "forgot_password";

    /// <summary>At most this many reset e-mails per account per hour (no inbox flooding by strangers).</summary>
    public const int MaxEmailsPerHour = 3;

    public async Task HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!await turnstile.VerifyAsync(command.CaptchaToken, command.Client.IpAddress, CaptchaAction, cancellationToken))
        {
            throw AuthenticationFailedException.CaptchaFailed();
        }

        if (!EmailAddress.TryCreate(command.Email, out var email))
        {
            return;
        }

        var user = await store.FindUserByEmailAsync(email!.Value, cancellationToken);
        if (user is null
            || user.IsSuperAdmin
            || user.Status != UserStatus.Active
            || !await store.IsOrganizationActiveAsync(user.OrganizationId, cancellationToken))
        {
            LogIgnored(logger, user?.Id, user is null ? "unknown_account" : "not_eligible");
            return;
        }

        if (!outbox.Enabled)
        {
            LogEmailOff(logger, user.Id);
            return;
        }

        var now = clock.UtcNow;
        if (await outbox.CountQueuedSinceAsync(user.Id, now.AddHours(-1), cancellationToken) >= MaxEmailsPerHour)
        {
            LogIgnored(logger, user.Id, "rate_limited");
            return;
        }

        outbox.Queue(EmailKind.PasswordReset, user.Id, user.OrganizationId);
        store.AddAudit(AuditEntry.Record(
            now, null, user.OrganizationId, "user.password-reset-requested", $"Password reset link requested for {user.Email}", "user", user.Id));
        await store.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Password reset request ignored for user {UserId}: {Reason}")]
    private static partial void LogIgnored(ILogger logger, Guid? userId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password reset requested for user {UserId}, but e-mail delivery is off (Email:Enabled)")]
    private static partial void LogEmailOff(ILogger logger, Guid userId);
}

public sealed record ResetPasswordCommand(string? Token, string? NewPassword, ClientInfo Client);

/// <summary>
/// Sets a new password from a reset link. The link works once and for 30 minutes; the reset ends every session and
/// does not sign in – the next sign-in still needs the authenticator code (threat T22).
/// </summary>
public sealed partial class ResetPasswordHandler(
    IAuthStore store,
    IPasswordHasher hasher,
    PasswordPolicy policy,
    IClock clock,
    ILogger<ResetPasswordHandler> logger)
{
    public async Task HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = clock.UtcNow;
        var token = command.Token?.Trim() ?? string.Empty;
        var resetToken = token.Length is >= 20 and <= 200
            ? await store.FindPasswordResetTokenAsync(SecureTokens.Hash(token), cancellationToken)
            : null;
        if (resetToken is null || !resetToken.IsUsable(now))
        {
            throw LinkInvalid();
        }

        var user = await store.FindUserByIdAsync(resetToken.UserId, cancellationToken);
        if (user is null
            || user.IsSuperAdmin
            || user.Status != UserStatus.Active
            || !await store.IsOrganizationActiveAsync(user.OrganizationId, cancellationToken))
        {
            throw LinkInvalid();
        }

        var organizationName = await store.GetOrganizationNameAsync(user.OrganizationId, cancellationToken);
        var violations = await policy.ValidateAsync(command.NewPassword, user.Email, organizationName, cancellationToken);
        if (violations.Count > 0)
        {
            throw new FluentValidation.ValidationException(
                violations.Select(v => new FluentValidation.Results.ValidationFailure("newPassword", v.Message) { ErrorCode = v.Code }));
        }

        user.ResetPassword(hasher.Hash(command.NewPassword!), now);
        resetToken.MarkUsed(now);
        await store.InvalidatePasswordResetTokensAsync(user.Id, now, cancellationToken);
        store.AddAudit(AuditEntry.Record(
            now, user.Id, user.OrganizationId, "user.password-reset", $"Password reset by e-mail link: {user.Email} (all sessions ended)", "user", user.Id));
        await store.SaveChangesAsync(cancellationToken);

        LogReset(logger, user.Id);
    }

    private static BusinessRuleException LinkInvalid() =>
        new("reset_link_invalid", "Reset link not valid", "This reset link is invalid, has already been used or has expired. Request a new one.");

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} reset the password by e-mail link; all sessions ended")]
    private static partial void LogReset(ILogger logger, Guid userId);
}

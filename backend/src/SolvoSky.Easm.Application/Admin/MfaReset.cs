using FluentValidation;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Admin;

/// <summary>
/// Proof from the acting administrator for a sensitive action (FR-AUTH-12, SEC-AUTH-11, threat T23): a fresh code from
/// their own authenticator; only an administrator without an authenticator (MFA switched off in Development) uses the
/// password instead.
/// </summary>
public sealed record StepUpProof(string? Code, string? Password);

public sealed class StepUpProofValidator : AbstractValidator<StepUpProof>
{
    public StepUpProofValidator()
    {
        RuleFor(x => x.Code).MaximumLength(10);
        RuleFor(x => x.Password).MaximumLength(1024);
    }
}

/// <summary>
/// Re-authentication of the signed-in administrator before a sensitive action. Codes are replay-protected (each works
/// once); wrong answers count as failed sign-ins, so five block the account for 15 minutes like at sign-in.
/// </summary>
public sealed class StepUpVerifier(IAdminStore store, IPasswordHasher hasher, IMfaSecretProtector secrets, AdminContext context)
{
    public async Task VerifyAsync(StepUpProof proof, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(proof);
        var actor = await store.FindUserAsync(context.ActorId, cancellationToken) ?? throw new ForbiddenException();
        var now = context.Now;

        if (actor.IsSignInBlocked(now))
        {
            throw new BusinessRuleException(
                "reauth_blocked",
                "Confirmation blocked",
                "Too many wrong confirmations. Wait 15 minutes and try again.");
        }

        bool confirmed;
        if (actor.HasMfa)
        {
            confirmed = Totp.TryVerify(secrets.Unprotect(actor.MfaSecretProtected!), proof.Code, now, out var step)
                && actor.TryAcceptTotpStep(step);
        }
        else
        {
            var password = proof.Password ?? string.Empty;
            confirmed = actor.PasswordHash is not null
                && password.Length is > 0 and <= 1024
                && hasher.Verify(actor.PasswordHash, password) != PasswordVerification.Failed;
        }

        if (!confirmed)
        {
            actor.RegisterFailedSignIn(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(
                "reauth_failed",
                "Confirmation failed",
                actor.HasMfa
                    ? "The code is not correct. Enter a new code from your authenticator app – each code works once."
                    : "The password is not correct.");
        }
    }
}

/// <summary>
/// Lost authenticator (spec 3 "Lost authenticator", FR-AUTH-09, threat T23): an administrator removes a user's
/// authenticator after confirming their own identity. All the user's sessions end, unused recovery codes are deleted,
/// the user is told by e-mail and must set up a new authenticator at the next sign-in. Audited.
/// Super Admin: any organisation user. Org Admin: Analysts of their own organisation (see TeamGuard).
/// </summary>
public sealed class ResetUserMfaHandler(IAdminStore store, StepUpVerifier stepUp, AdminContext context, IEmailOutbox outbox)
{
    public async Task HandleAsync(Guid id, StepUpProof proof, CancellationToken cancellationToken)
    {
        var user = await UserChecks.LoadOrganizationUserAsync(store, id, cancellationToken);
        if (user.Id == context.ActorId)
        {
            throw new ForbiddenException("not_own_account", "You cannot reset your own authenticator here.");
        }

        if (user.Status != UserStatus.Active || !user.HasMfa)
        {
            throw new BusinessRuleException(
                "mfa_not_set_up",
                "No authenticator to reset",
                "This user has no authenticator set up. They set one up at their next sign-in.");
        }

        await stepUp.VerifyAsync(proof, cancellationToken);

        user.ResetMfa();
        await store.RemoveUnusedRecoveryCodesAsync(user.Id, cancellationToken);
        if (outbox.Enabled)
        {
            outbox.Queue(EmailKind.MfaReset, user.Id, user.OrganizationId);
        }

        context.Audit(
            user.OrganizationId,
            "user.mfa-reset",
            $"Two-step verification reset: {user.Email} (sessions ended, new authenticator required at next sign-in)",
            "user",
            user.Id);
        await store.SaveChangesAsync(cancellationToken);
    }
}
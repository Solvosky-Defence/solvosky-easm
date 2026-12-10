using System.Security.Cryptography;

using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Authentication;

/// <summary>
/// Asks the signed-in person to prove who they are again before a sensitive action (SRS FR-AUTH-12): their password
/// and, with two-step verification, a fresh authenticator code. Wrong entries count towards the normal sign-in block
/// (5 failures, 15 minutes), so a stolen session cannot be used to guess the password.
/// Failures are 422, never 401: a 401 would make the browser renew or end the session.
/// </summary>
public sealed class Reauthentication(
    IAuthStore store,
    IPasswordHasher hasher,
    IMfaSecretProtector secrets,
    ICurrentUser currentUser,
    IClock clock,
    IOptions<AuthOptions> options)
{
    public const string FailedCode = "reauthentication_failed";

    /// <summary>Throws unless the password (and code) are right. The used code is saved with the caller's changes.</summary>
    public async Task ConfirmAsync(string? password, string? code, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException();
        var user = await store.FindUserByIdAsync(userId, cancellationToken) ?? throw new ForbiddenException();
        var now = clock.UtcNow;

        if (user.IsSignInBlocked(now))
        {
            throw Failed("Too many wrong attempts. Wait 15 minutes and try again.");
        }

        var passwordOk = user.Status == UserStatus.Active
            && user.PasswordHash is { } hash
            && !string.IsNullOrEmpty(password)
            && hasher.Verify(hash, password) != PasswordVerification.Failed;

        if (!passwordOk || (options.Value.RequireMfa && !AcceptCode(user, code, now)))
        {
            user.RegisterFailedSignIn(now);
            store.AddAudit(AuditEntry.Record(now, userId, user.OrganizationId, "user.reauthentication-failed", "Identity check for a sensitive action failed", "user", userId));
            await store.SaveChangesAsync(cancellationToken);
            throw Failed("The password or authenticator code is not correct. A code works only once: if you just used it, wait for the next one.");
        }
    }

    private bool AcceptCode(User user, string? code, DateTimeOffset now)
    {
        if (!user.HasMfa || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var secret = secrets.Unprotect(user.MfaSecretProtected!);
        try
        {
            return Totp.TryVerify(secret, code, now, out var step) && user.TryAcceptTotpStep(step);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static BusinessRuleException Failed(string message) => new(FailedCode, "Identity not confirmed", message);
}
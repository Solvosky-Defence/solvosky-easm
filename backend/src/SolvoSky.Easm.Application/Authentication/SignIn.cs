using System.Security.Cryptography;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Authentication;

/// <summary>Request context recorded on the session (never used for authorization decisions).</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent);

/// <summary>What the client must do after the password step.</summary>
public enum SignInNextStep
{
    /// <summary>Enter the 6-digit authenticator code.</summary>
    Mfa,

    /// <summary>Activation: choose a permanent password.</summary>
    SetPassword,

    /// <summary>Activation: enrol the authenticator app.</summary>
    EnrolMfa,

    /// <summary>Signed in; the session is in the response (only when MFA is not required – Development).</summary>
    Done,
}

public sealed record SignInStepResult(SignInNextStep Next, string StepToken, DateTimeOffset ExpiresAt);

/// <summary>Either another step is needed, or (MFA not required) the session has started.</summary>
public sealed record SignInOutcome(SignInStepResult? Step, SignInSession? Session)
{
    public static SignInOutcome Continue(SignInStepResult step) => new(step, null);

    public static SignInOutcome SignedIn(SignInSession session) => new(null, session);
}

public sealed record SignedInUser(Guid Id, string DisplayName, string Email, UserRole Role, Guid? OrganizationId, LoginSurface Surface);

/// <summary>A completed sign-in. The refresh token and CSRF token go into cookies, never into JavaScript-readable storage.</summary>
public sealed record SignInSession(
    AccessToken AccessToken,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    string CsrfToken,
    SignedInUser User,
    IReadOnlyList<string>? RecoveryCodes = null);

/// <summary>Shared building blocks for the sign-in use cases.</summary>
public sealed partial class SignInService(
    IAuthStore store,
    IAccessTokenIssuer accessTokens,
    IStepTokenProtector stepTokens,
    IClock clock,
    IOptions<AuthOptions> options,
    ILogger<SignInService> logger)
{
    private readonly AuthOptions _options = options.Value;

    public DateTimeOffset Now => clock.UtcNow;

    public AuthOptions Options => _options;

    public SignInStepResult IssueStep(User user, SignInNextStep next, LoginSurface surface)
    {
        var (purpose, lifetime) = next == SignInNextStep.Mfa
            ? (StepPurpose.MfaChallenge, _options.MfaChallengeLifetime)
            : (StepPurpose.Activation, _options.ActivationLifetime);

        var token = stepTokens.Protect(new StepToken(purpose, user.Id, surface, user.SecurityStamp), lifetime);
        return new SignInStepResult(next, token, Now.Add(lifetime));
    }

    /// <summary>
    /// Reads a step token and re-loads the user. Fails if the token expired, has the wrong purpose, or the user's
    /// security stamp changed since it was issued (e.g. invitation re-sent, password changed, account disabled).
    /// </summary>
    public Task<(User User, LoginSurface Surface)> ReadStepAsync(string? token, StepPurpose purpose, CancellationToken cancellationToken) =>
        ReadStepAsync(token, [purpose], cancellationToken);

    /// <summary>
    /// Lost authenticator: after the e-mailed code, the only step that may set up the new authenticator. The client
    /// sees the usual "set up your authenticator" step.
    /// </summary>
    public SignInStepResult IssueNewAuthenticatorStep(User user, LoginSurface surface)
    {
        var lifetime = _options.ActivationLifetime;
        var token = stepTokens.Protect(new StepToken(StepPurpose.MfaReEnrol, user.Id, surface, user.SecurityStamp), lifetime);
        return new SignInStepResult(SignInNextStep.EnrolMfa, token, Now.Add(lifetime));
    }

    /// <summary>
    /// Reads a step that may set up an authenticator: the activation step, or – after "Lost your authenticator?" –
    /// only the step issued after the e-mailed code. A password-only step never replaces a reset authenticator.
    /// </summary>
    public async Task<(User User, LoginSurface Surface)> ReadEnrolmentStepAsync(string? token, CancellationToken cancellationToken)
    {
        var (user, surface, purpose) = await ReadStepCoreAsync(token, [StepPurpose.Activation, StepPurpose.MfaReEnrol], cancellationToken);
        if (user.AwaitsNewAuthenticator != (purpose == StepPurpose.MfaReEnrol))
        {
            throw AuthenticationFailedException.StepExpired();
        }

        return (user, surface);
    }

    /// <summary>Lost authenticator: a step token for entering the e-mailed code (same lifetime as an e-mailed code).</summary>
    public SignInStepResult IssueRecoveryStep(User user, LoginSurface surface)
    {
        var lifetime = EmailOtp.Lifetime + TimeSpan.FromMinutes(5);
        var token = stepTokens.Protect(new StepToken(StepPurpose.MfaRecovery, user.Id, surface, user.SecurityStamp), lifetime);
        return new SignInStepResult(SignInNextStep.Mfa, token, Now.Add(lifetime));
    }

    /// <summary>As <see cref="ReadStepAsync(string?, StepPurpose, CancellationToken)"/>, accepting any of the purposes.</summary>
    public async Task<(User User, LoginSurface Surface)> ReadStepAsync(string? token, IReadOnlyCollection<StepPurpose> purposes, CancellationToken cancellationToken)
    {
        var (user, surface, _) = await ReadStepCoreAsync(token, purposes, cancellationToken);
        return (user, surface);
    }

    private async Task<(User User, LoginSurface Surface, StepPurpose Purpose)> ReadStepCoreAsync(
        string? token,
        IReadOnlyCollection<StepPurpose> purposes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(purposes);
        var step = stepTokens.Unprotect(token);
        if (step is null || !purposes.Contains(step.Purpose))
        {
            throw AuthenticationFailedException.StepExpired();
        }

        var user = await store.FindUserByIdAsync(step.UserId, cancellationToken);
        if (user is null
            || !string.Equals(user.SecurityStamp, step.SecurityStamp, StringComparison.Ordinal)
            || user.Status == UserStatus.Disabled
            || !await store.IsOrganizationActiveAsync(user.OrganizationId, cancellationToken))
        {
            throw AuthenticationFailedException.StepExpired();
        }

        if (user.IsSignInBlocked(Now))
        {
            throw new AuthenticationFailedException();
        }

        return (user, step.Surface, step.Purpose);
    }

    /// <summary>Starts a session and issues access + refresh tokens (SEC-AUTH-06/07).</summary>
    public SignInSession StartSession(User user, LoginSurface surface, ClientInfo client, IReadOnlyList<string>? recoveryCodes = null)
    {
        var now = Now;
        user.RecordSuccessfulSignIn(now);

        var session = UserSession.Start(
            user.Id,
            surface,
            user.SecurityStamp,
            now,
            _options.RefreshTokenLifetime,
            _options.IdleTimeout(surface),
            client.IpAddress,
            client.UserAgent);
        store.AddSession(session);
        store.AddAudit(AuditEntry.Record(
            now,
            user.Id,
            user.OrganizationId,
            "auth.signed-in",
            surface == LoginSurface.CPanel ? "Signed in to the CPanel" : "Signed in to the workspace",
            "user",
            user.Id,
            client.IpAddress));

        var refreshToken = SecureTokens.NewToken();
        store.AddRefreshToken(Domain.Identity.RefreshToken.Issue(session.Id, SecureTokens.Hash(refreshToken), session.ExpiresAt));

        LogSessionStarted(logger, user.Id, session.Id, surface);

        return new SignInSession(
            accessTokens.Issue(user, session),
            refreshToken,
            session.ExpiresAt,
            SecureTokens.NewToken(),
            ToSignedInUser(user, surface),
            recoveryCodes);
    }

    public static SignedInUser ToSignedInUser(User user, LoginSurface surface) =>
        new(user.Id, user.DisplayName, user.Email, user.Role, user.OrganizationId, surface);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId} started for user {UserId} on {Surface}")]
    private static partial void LogSessionStarted(ILogger logger, Guid userId, Guid sessionId, LoginSurface surface);
}

public sealed record PasswordSignInCommand(string? Email, string? Password, string? CaptchaToken, LoginSurface Surface, ClientInfo Client);

/// <summary>
/// Step 1 of sign-in (spec 3.1/3.2, FR-AUTH-01/03/13/15): CAPTCHA → account → password or temporary password.
/// Every failure returns the same generic error and does the same amount of work (threat T13).
/// </summary>
public sealed partial class PasswordSignInHandler(
    SignInService signIn,
    IAuthStore store,
    IPasswordHasher hasher,
    ITurnstileVerifier turnstile,
    IClientSignInThrottle throttle,
    ILogger<PasswordSignInHandler> logger)
{
    public const string CaptchaAction = "login";

    /// <summary>Hash of a random value, verified when the account does not exist, so timing does not reveal it.</summary>
    private static string? s_dummyHash;

    private string DummyHash => s_dummyHash ??= hasher.Hash(SecureTokens.NewToken());

    public async Task<SignInOutcome> HandleAsync(PasswordSignInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!await turnstile.VerifyAsync(command.CaptchaToken, command.Client.IpAddress, CaptchaAction, cancellationToken))
        {
            throw AuthenticationFailedException.CaptchaFailed();
        }

        var password = command.Password ?? string.Empty;
        if (password.Length is 0 or > 1024 || !EmailAddress.TryCreate(command.Email, out var email))
        {
            hasher.Verify(DummyHash, password);
            throw new AuthenticationFailedException();
        }

        var user = await store.FindUserByEmailAsync(email!.Value, cancellationToken);
        if (user is null)
        {
            hasher.Verify(DummyHash, password);
            LogFailed(logger, null, "unknown_account");
            throw new AuthenticationFailedException();
        }

        var now = signIn.Now;
        var clientIp = command.Client.IpAddress;
        var surfaceMatches = user.IsSuperAdmin == (command.Surface == LoginSurface.CPanel);
        var allowed = surfaceMatches
            && user.Status != UserStatus.Disabled
            && !user.IsSignInBlocked(now)
            && !await throttle.IsBlockedAsync(user.Id, clientIp, now, cancellationToken)
            && await store.IsOrganizationActiveAsync(user.OrganizationId, cancellationToken);

        // Which secret does this account accept right now?
        // Until the person has chosen their own password, only the (unexpired) temporary password is accepted.
        string? expectedHash = user.AwaitsOwnPassword
            ? (user.HasValidInvitation(now) ? user.InvitationPasswordHash : null)
            : user.Status is UserStatus.SetupPending or UserStatus.Active ? user.PasswordHash : null;

        var verification = hasher.Verify(expectedHash ?? DummyHash, password);
        var passwordOk = expectedHash is not null && verification != PasswordVerification.Failed;

        if (!allowed || !passwordOk)
        {
            // Wrong surface / disabled / blocked accounts are not counted again; wrong secrets are – per account and
            // address, so a stranger cannot lock the owner out (the owner's own address stays free).
            if (allowed)
            {
                await throttle.RegisterFailureAsync(user.Id, clientIp, now, cancellationToken);
            }

            LogFailed(logger, user.Id, allowed ? "wrong_secret" : "not_allowed");
            throw new AuthenticationFailedException();
        }

        await throttle.ResetAsync(user.Id, clientIp, cancellationToken);
        var requireMfa = signIn.Options.RequireMfa;
        SignInOutcome result;
        switch (user.Status)
        {
            case var _ when user.AwaitsOwnPassword:
                user.StartActivation(); // new security stamp: step tokens from an earlier attempt stop working
                result = SignInOutcome.Continue(signIn.IssueStep(user, SignInNextStep.SetPassword, command.Surface));
                break;

            case UserStatus.SetupPending when requireMfa:
                result = SignInOutcome.Continue(signIn.IssueStep(user, SignInNextStep.EnrolMfa, command.Surface));
                break;

            case UserStatus.SetupPending:
                user.ActivateWithoutMfa();
                result = SignInOutcome.SignedIn(signIn.StartSession(user, command.Surface, command.Client));
                break;

            default:
                if (verification == PasswordVerification.SuccessRehashNeeded)
                {
                    user.UpgradePasswordHash(hasher.Hash(password));
                }

                // An authenticator reset by e-mail and not replaced yet: the password alone must not set up a new one,
                // so this sign-in continues at the code step, where "Lost your authenticator?" proves the e-mail again.
                result = !requireMfa
                    ? SignInOutcome.SignedIn(signIn.StartSession(user, command.Surface, command.Client))
                    : SignInOutcome.Continue(signIn.IssueStep(
                        user,
                        user.HasMfa || user.AwaitsNewAuthenticator ? SignInNextStep.Mfa : SignInNextStep.EnrolMfa,
                        command.Surface));
                break;
        }

        await store.SaveChangesAsync(cancellationToken);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password sign-in failed for user {UserId}: {Reason}")]
    private static partial void LogFailed(ILogger logger, Guid? userId, string reason);
}

public sealed record MfaSignInCommand(string? StepToken, string? Code, string? RecoveryCode, ClientInfo Client);

/// <summary>Step 2 of sign-in: TOTP code (replay-protected) or a single-use recovery code (FR-AUTH-09).</summary>
public sealed partial class MfaSignInHandler(
    SignInService signIn,
    IAuthStore store,
    IMfaSecretProtector secrets,
    ILogger<MfaSignInHandler> logger)
{
    public async Task<SignInSession> HandleAsync(MfaSignInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (user, surface) = await signIn.ReadStepAsync(command.StepToken, StepPurpose.MfaChallenge, cancellationToken);
        if (user.AwaitsNewAuthenticator)
        {
            throw new BusinessRuleException(
                "new_authenticator_pending",
                "Set up your new authenticator",
                "Your authenticator was reset. Choose \"Lost your authenticator?\" to get a code by email, then set up the new one.");
        }

        if (user.Status != UserStatus.Active || !user.HasMfa)
        {
            throw AuthenticationFailedException.StepExpired();
        }

        var now = signIn.Now;
        var accepted = false;

        if (!string.IsNullOrWhiteSpace(command.RecoveryCode))
        {
            var code = await store.FindUnusedRecoveryCodeAsync(user.Id, RecoveryCodes.Hash(command.RecoveryCode), cancellationToken);
            if (code is not null)
            {
                code.MarkUsed(now);
                accepted = true;
                LogRecoveryCodeUsed(logger, user.Id);
            }
        }
        else
        {
            var secret = secrets.Unprotect(user.MfaSecretProtected!, out var encryptedWithOlderKey);
            try
            {
                if (Totp.TryVerify(secret, command.Code, now, out var step) && user.TryAcceptTotpStep(step))
                {
                    accepted = true;
                    if (encryptedWithOlderKey)
                    {
                        // Key rotation (SEC-DATA-04): same authenticator, its secret encrypted again with the current key.
                        user.ReprotectMfaSecret(secrets.Protect(secret));
                        LogSecretReprotected(logger, user.Id);
                    }
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(secret);
            }
        }

        if (!accepted)
        {
            user.RegisterFailedSignIn(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFailedException();
        }

        var session = signIn.StartSession(user, surface, command.Client);
        await store.SaveChangesAsync(cancellationToken);
        return session;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recovery code used by user {UserId}")]
    private static partial void LogRecoveryCodeUsed(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Authenticator secret of user {UserId} encrypted again with the current key")]
    private static partial void LogSecretReprotected(ILogger logger, Guid userId);
}
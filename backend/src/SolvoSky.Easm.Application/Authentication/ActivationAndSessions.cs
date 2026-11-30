using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Authentication;

public sealed record SetInitialPasswordCommand(string? StepToken, string? NewPassword, ClientInfo Client);

/// <summary>Activation step 1 (spec 2.1 step 5): choose a permanent password that passes the password policy.</summary>
public sealed class SetInitialPasswordHandler(
    SignInService signIn,
    IAuthStore store,
    IPasswordHasher hasher,
    PasswordPolicy policy)
{
    public async Task<SignInOutcome> HandleAsync(SetInitialPasswordCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (user, surface) = await signIn.ReadStepAsync(command.StepToken, StepPurpose.Activation, cancellationToken);
        if (user.Status != UserStatus.SetupPending)
        {
            throw AuthenticationFailedException.StepExpired();
        }

        var organizationName = await store.GetOrganizationNameAsync(user.OrganizationId, cancellationToken);
        var violations = await policy.ValidateAsync(command.NewPassword, user.Email, organizationName, cancellationToken);
        if (violations.Count > 0)
        {
            throw new FluentValidation.ValidationException(
                violations.Select(v => new FluentValidation.Results.ValidationFailure("newPassword", v.Message) { ErrorCode = v.Code }));
        }

        user.SetPassword(hasher.Hash(command.NewPassword!), signIn.Now);

        SignInOutcome next;
        if (signIn.Options.RequireMfa)
        {
            next = SignInOutcome.Continue(signIn.IssueStep(user, SignInNextStep.EnrolMfa, surface)); // stamp changed → new token
        }
        else
        {
            user.ActivateWithoutMfa();
            next = SignInOutcome.SignedIn(signIn.StartSession(user, surface, command.Client));
        }

        await store.SaveChangesAsync(cancellationToken);
        return next;
    }
}

public sealed record MfaEnrolment(string OtpAuthUri, string ManualKey, int Digits, int PeriodSeconds);

/// <summary>Activation step 2a (spec 2.1 step 6): create a new authenticator secret (QR code + manual key).</summary>
public sealed class BeginMfaEnrolmentHandler(
    SignInService signIn,
    IAuthStore store,
    IMfaSecretProtector secrets)
{
    public async Task<MfaEnrolment> HandleAsync(string? stepToken, CancellationToken cancellationToken)
    {
        var (user, _) = await signIn.ReadStepAsync(stepToken, StepPurpose.Activation, cancellationToken);
        if (!user.CanEnrolMfa)
        {
            throw AuthenticationFailedException.StepExpired();
        }

        var secret = Totp.NewSecret();
        user.BeginMfaEnrolment(secrets.Protect(secret));
        await store.SaveChangesAsync(cancellationToken);

        return new MfaEnrolment(
            Totp.BuildUri(signIn.Options.MfaIssuerName, user.Email, secret),
            Base32.EncodeGrouped(secret),
            Totp.Digits,
            Totp.StepSeconds);
    }
}

public sealed record ConfirmMfaEnrolmentCommand(string? StepToken, string? Code, ClientInfo Client);

/// <summary>
/// Activation step 2b (spec 2.1 step 7): a valid code proves the app is set up. The account becomes Active,
/// recovery codes are created (shown once) and the first real session starts.
/// </summary>
public sealed partial class ConfirmMfaEnrolmentHandler(
    SignInService signIn,
    IAuthStore store,
    IMfaSecretProtector secrets,
    ILogger<ConfirmMfaEnrolmentHandler> logger)
{
    public async Task<SignInSession> HandleAsync(ConfirmMfaEnrolmentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (user, surface) = await signIn.ReadStepAsync(command.StepToken, StepPurpose.Activation, cancellationToken);
        if (!user.CanEnrolMfa || user.MfaSecretProtected is null)
        {
            throw AuthenticationFailedException.StepExpired();
        }

        var now = signIn.Now;
        if (!Totp.TryVerify(secrets.Unprotect(user.MfaSecretProtected), command.Code, now, out var step))
        {
            user.RegisterFailedSignIn(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFailedException("invalid_code", "The code is not correct. Check the time on your phone and try again.");
        }

        user.CompleteActivation(step, now);

        var codes = RecoveryCodes.Generate();
        await store.ReplaceRecoveryCodesAsync(user.Id, codes.Select(c => RecoveryCode.Create(user.Id, RecoveryCodes.Hash(c))), cancellationToken);

        var session = signIn.StartSession(user, surface, command.Client, codes);
        await store.SaveChangesAsync(cancellationToken);

        LogActivated(logger, user.Id);
        return session;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} completed activation (password + MFA)")]
    private static partial void LogActivated(ILogger logger, Guid userId);
}

public sealed record RefreshSessionCommand(string? RefreshToken);

/// <summary>
/// Exchanges a refresh token for new tokens (SEC-AUTH-07). Each refresh token works once; presenting a used one
/// revokes the whole session (token theft detection, threat T6).
/// </summary>
public sealed partial class RefreshSessionHandler(
    SignInService signIn,
    IAuthStore store,
    IAccessTokenIssuer accessTokens,
    ILogger<RefreshSessionHandler> logger)
{
    public async Task<SignInSession> HandleAsync(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.RefreshToken) || command.RefreshToken.Length > 128)
        {
            throw AuthenticationFailedException.SessionEnded();
        }

        var now = signIn.Now;
        var token = await store.FindRefreshTokenAsync(SecureTokens.Hash(command.RefreshToken), cancellationToken);
        if (token is null)
        {
            throw AuthenticationFailedException.SessionEnded();
        }

        var session = await store.FindSessionAsync(token.SessionId, cancellationToken)
            ?? throw AuthenticationFailedException.SessionEnded();

        if (token.UsedAt is not null)
        {
            session.Revoke(now, "refresh_token_reuse");
            await store.SaveChangesAsync(cancellationToken);
            LogReuse(logger, session.UserId, session.Id);
            throw AuthenticationFailedException.SessionEnded();
        }

        var user = await store.FindUserByIdAsync(session.UserId, cancellationToken);
        if (user is null
            || !session.IsActive(now)
            || token.ExpiresAt <= now
            || user.Status != UserStatus.Active
            || !string.Equals(user.SecurityStamp, session.SecurityStamp, StringComparison.Ordinal)
            || !await store.IsOrganizationActiveAsync(user.OrganizationId, cancellationToken))
        {
            session.Revoke(now, "refresh_rejected");
            await store.SaveChangesAsync(cancellationToken);
            throw AuthenticationFailedException.SessionEnded();
        }

        token.MarkUsed(now);
        session.Touch(now);

        var newRefreshToken = SecureTokens.NewToken();
        store.AddRefreshToken(RefreshToken.Issue(session.Id, SecureTokens.Hash(newRefreshToken), session.ExpiresAt));
        await store.SaveChangesAsync(cancellationToken);

        return new SignInSession(
            accessTokens.Issue(user, session),
            newRefreshToken,
            session.ExpiresAt,
            SecureTokens.NewToken(),
            SignInService.ToSignedInUser(user, session.Surface));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}; session {SessionId} revoked")]
    private static partial void LogReuse(ILogger logger, Guid userId, Guid sessionId);
}

/// <summary>Sign-out: the session and all its refresh tokens stop working immediately (FR-AUTH-05).</summary>
public sealed class SignOutHandler(SignInService signIn, IAuthStore store)
{
    public async Task HandleAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await store.FindSessionAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return;
        }

        session.Revoke(signIn.Now, "sign_out");
        await store.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Per-request session check (SEC-AUTH-06/08): the access token is only accepted while its session is active,
/// not idle for longer than the timeout, the user is active with the same security stamp, and the organisation
/// is active. Activity is written at most once a minute.
/// </summary>
public sealed class SessionValidator(IAuthStore store, SignInService signIn)
{
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    public async Task<bool> IsValidAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
    {
        var state = await store.GetSessionStateAsync(sessionId, cancellationToken);
        var now = signIn.Now;

        if (state is null
            || state.Session.UserId != userId
            || !state.Session.IsActive(now)
            || state.UserStatus != UserStatus.Active
            || !string.Equals(state.UserSecurityStamp, state.Session.SecurityStamp, StringComparison.Ordinal)
            || !state.OrganizationActive)
        {
            return false;
        }

        if (now - state.Session.LastSeenAt >= TouchInterval)
        {
            await store.TouchSessionAsync(sessionId, now, cancellationToken);
        }

        return true;
    }
}
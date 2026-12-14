using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Authentication;

/// <summary>Section <c>Auth</c> (SECURITY-REQUIREMENTS SEC-AUTH-06/07/08, decision S3). Validated at API start-up.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>HMAC-SHA256 signing key, base64, at least 32 bytes. Secret: user-secrets locally, secret store in production.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = "solvosky-easm";

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(7);

    public TimeSpan CustomerIdleTimeout { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan CPanelIdleTimeout { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Restricted activation session (set password + enrol MFA).</summary>
    public TimeSpan ActivationLifetime { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Time to enter the TOTP code after the password was accepted.</summary>
    public TimeSpan MfaChallengeLifetime { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Authenticator (TOTP) step at sign-in (SEC-AUTH-04). Always true outside Development: the API refuses to start
    /// with false in any other environment. Set to false only in appsettings.Development.json for repeated local testing.
    /// </summary>
    public bool RequireMfa { get; set; } = true;

    /// <summary>Issuer name shown in authenticator apps.</summary>
    public string MfaIssuerName { get; set; } = "SolvoSky Defender";

    public TimeSpan IdleTimeout(LoginSurface surface) => surface == LoginSurface.CPanel ? CPanelIdleTimeout : CustomerIdleTimeout;

    public static string Audience(LoginSurface surface) => surface == LoginSurface.CPanel ? "solvosky-easm-cpanel" : "solvosky-easm-app";

    public bool IsValid() =>
        SigningKeyBytes() is { Length: >= 32 }
        && !string.IsNullOrWhiteSpace(Issuer)
        && AccessTokenLifetime > TimeSpan.Zero && AccessTokenLifetime <= TimeSpan.FromHours(24)
        && RefreshTokenLifetime > TimeSpan.Zero && RefreshTokenLifetime <= TimeSpan.FromDays(30)
        && CustomerIdleTimeout > TimeSpan.Zero && CPanelIdleTimeout > TimeSpan.Zero
        && ActivationLifetime > TimeSpan.Zero && ActivationLifetime <= TimeSpan.FromHours(1)
        && MfaChallengeLifetime > TimeSpan.Zero && MfaChallengeLifetime <= TimeSpan.FromMinutes(15);

    public byte[]? SigningKeyBytes()
    {
        try
        {
            return string.IsNullOrWhiteSpace(SigningKey) ? null : Convert.FromBase64String(SigningKey);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>Section <c>Turnstile</c> (SEC-AUTH-13). The secret key is a secret.</summary>
public sealed class TurnstileOptions
{
    public const string SectionName = "Turnstile";

    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Hostnames the widget may be solved on (e.g. app.solvosky.com). Empty = not checked (Development test keys).</summary>
    public string[] AllowedHostnames { get; set; } = [];
}

/// <summary>Purpose of a short-lived step token between sign-in steps.</summary>
public enum StepPurpose
{
    /// <summary>Password accepted, TOTP code required.</summary>
    MfaChallenge,

    /// <summary>Restricted activation session: only set password / enrol MFA.</summary>
    Activation,

    /// <summary>Lost authenticator: password accepted, waiting for the one-time code sent by e-mail.</summary>
    MfaRecovery,

    /// <summary>
    /// Lost authenticator: the e-mailed code was correct; only this step may set up the new authenticator (a plain
    /// password sign-in never can).
    /// </summary>
    MfaReEnrol,
}

public sealed record StepToken(StepPurpose Purpose, Guid UserId, LoginSurface Surface, string SecurityStamp);

/// <summary>Encrypts, signs and time-limits step tokens (Data Protection). A changed security stamp invalidates them.</summary>
public interface IStepTokenProtector
{
    string Protect(StepToken token, TimeSpan lifetime);

    /// <summary>Null when the token is invalid, tampered with or expired.</summary>
    StepToken? Unprotect(string? token);
}

/// <summary>Encrypts TOTP secrets at rest (SEC-DATA-03).</summary>
public interface IMfaSecretProtector
{
    string Protect(byte[] secret);

    byte[] Unprotect(string protectedSecret);

    /// <summary>
    /// As <see cref="Unprotect(string)"/>. <paramref name="encryptedWithOlderKey"/> is true when the secret was
    /// encrypted with an older key than the current one and should be encrypted again (key rotation, SEC-DATA-04).
    /// </summary>
    byte[] Unprotect(string protectedSecret, out bool encryptedWithOlderKey)
    {
        encryptedWithOlderKey = false;
        return Unprotect(protectedSecret);
    }
}

/// <summary>Server-side Cloudflare Turnstile verification (SEC-AUTH-13). Fails closed.</summary>
public interface ITurnstileVerifier
{
    Task<bool> VerifyAsync(string? token, string? remoteIp, string expectedAction, CancellationToken cancellationToken);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Creates signed access tokens (implemented in the API with the JWT library).</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user, UserSession session);
}

/// <summary>Snapshot used for the per-request session check.</summary>
public sealed record SessionState(
    UserSession Session,
    UserStatus UserStatus,
    string UserSecurityStamp,
    bool OrganizationActive);

/// <summary>Persistence for sign-in (implemented in Infrastructure).</summary>
public interface IAuthStore
{
    Task<User?> FindUserByEmailAsync(string normalisedEmail, CancellationToken cancellationToken);

    Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>True for Super Admins (no organisation) and for users of an active organisation.</summary>
    Task<bool> IsOrganizationActiveAsync(Guid? organizationId, CancellationToken cancellationToken);

    Task<string?> GetOrganizationNameAsync(Guid? organizationId, CancellationToken cancellationToken);

    void AddSession(UserSession session);

    void AddRefreshToken(RefreshToken token);

    Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken);

    Task<UserSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<SessionState?> GetSessionStateAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Updates last activity without loading the entity (cheap, per request).</summary>
    Task TouchSessionAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Deletes unused recovery codes of the user and stores the new ones.</summary>
    Task ReplaceRecoveryCodesAsync(Guid userId, IEnumerable<RecoveryCode> codes, CancellationToken cancellationToken);

    Task<RecoveryCode?> FindUnusedRecoveryCodeAsync(Guid userId, string codeHash, CancellationToken cancellationToken);

    /// <summary>The newest e-mailed one-time code of the user, or null.</summary>
    Task<EmailOtp?> FindLatestEmailOtpAsync(Guid userId, CancellationToken cancellationToken);

    Task<PasswordResetToken?> FindPasswordResetTokenAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Marks every unused reset link of the user as used (after a reset, or when a newer link is sent).</summary>
    Task InvalidatePasswordResetTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Adds an audit entry, saved with the next <see cref="SaveChangesAsync"/>.</summary>
    void AddAudit(AuditEntry entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// 401 – sign-in failed. The message is deliberately generic: it never says whether the email exists, which
/// factor was wrong, or that the account is temporarily blocked (SEC-AUTH-03, threat T13).
/// </summary>
public sealed class AuthenticationFailedException : AppException
{
    public const string InvalidCredentialsCode = "invalid_credentials";

    public AuthenticationFailedException(
        string code = InvalidCredentialsCode,
        string message = "The sign-in details are not correct. Check them and try again. After several failed attempts, wait 15 minutes.")
        : base(code, "Sign-in failed", message)
    {
    }

    public static AuthenticationFailedException CaptchaFailed() =>
        new("captcha_failed", "The security check failed or expired. Complete it again.");

    public static AuthenticationFailedException StepExpired() =>
        new("step_expired", "This step has expired. Please sign in again.");

    public static AuthenticationFailedException SessionEnded() =>
        new("session_ended", "Your session has ended. Please sign in again.");
}
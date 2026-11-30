using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Identity;

/// <summary>Where the user signed in (SEC-AUTH-12). Each surface accepts only its own account type.</summary>
public enum LoginSurface
{
    /// <summary>Customer portal <c>/login</c> – Org Admins and Analysts.</summary>
    Customer,

    /// <summary>Internal CPanel <c>/admin/login</c> – Super Admins.</summary>
    CPanel,
}

/// <summary>
/// A signed-in session (SEC-AUTH-06/08). The session ID is carried in the access token (<c>sid</c>) and checked on
/// every request, so revocation, idle timeout and security-stamp changes take effect immediately.
/// </summary>
public sealed class UserSession : Entity
{
    public const int UserAgentMaxLength = 256;

    private UserSession()
    {
    }

    public Guid UserId { get; private set; }

    public LoginSurface Surface { get; private set; }

    /// <summary>User's security stamp when the session started; a different current stamp ends the session.</summary>
    public string SecurityStamp { get; private set; } = string.Empty;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    /// <summary>Absolute end – the user must sign in again after this (7 days by default).</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public int IdleTimeoutSeconds { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokeReason { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public static UserSession Start(
        Guid userId,
        LoginSurface surface,
        string securityStamp,
        DateTimeOffset now,
        TimeSpan absoluteLifetime,
        TimeSpan idleTimeout,
        string? ipAddress,
        string? userAgent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(securityStamp);
        if (absoluteLifetime <= TimeSpan.Zero || idleTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteLifetime), "Session lifetimes must be positive.");
        }

        return new UserSession
        {
            UserId = userId,
            Surface = surface,
            SecurityStamp = securityStamp,
            StartedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.Add(absoluteLifetime),
            IdleTimeoutSeconds = (int)Math.Ceiling(idleTimeout.TotalSeconds),
            IpAddress = ipAddress is { Length: > 45 } ? ipAddress[..45] : ipAddress,
            UserAgent = userAgent is { Length: > UserAgentMaxLength } ? userAgent[..UserAgentMaxLength] : userAgent,
        };
    }

    public bool IsActive(DateTimeOffset now) =>
        RevokedAt is null
        && now < ExpiresAt
        && now - LastSeenAt < TimeSpan.FromSeconds(IdleTimeoutSeconds);

    public void Touch(DateTimeOffset now)
    {
        if (now > LastSeenAt)
        {
            LastSeenAt = now;
        }
    }

    public void Revoke(DateTimeOffset now, string reason)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokeReason = reason.Length > 64 ? reason[..64] : reason;
    }
}

/// <summary>
/// One refresh token of a session (SEC-AUTH-07). Only the SHA-256 hash is stored. Each token can be used once;
/// using an already used token means it was stolen and copied, so the whole session is revoked.
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
    }

    public Guid SessionId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static RefreshToken Issue(Guid sessionId, string tokenHash, DateTimeOffset expiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        return new RefreshToken { SessionId = sessionId, TokenHash = tokenHash, ExpiresAt = expiresAt };
    }

    public void MarkUsed(DateTimeOffset now) => UsedAt = now;
}

/// <summary>Single-use MFA recovery code (SEC-AUTH-05). Only the hash is stored; the code is shown once.</summary>
public sealed class RecoveryCode : Entity
{
    private RecoveryCode()
    {
    }

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public DateTimeOffset? UsedAt { get; private set; }

    public static RecoveryCode Create(Guid userId, string codeHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);
        return new RecoveryCode { UserId = userId, CodeHash = codeHash };
    }

    public void MarkUsed(DateTimeOffset now) => UsedAt = now;
}
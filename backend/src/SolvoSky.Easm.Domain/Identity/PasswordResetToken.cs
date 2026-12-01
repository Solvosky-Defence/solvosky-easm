using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Identity;

/// <summary>
/// One "forgot password" link (SEC-AUTH-09, FR-AUTH-07): only the SHA-256 hash of the 256-bit token is stored,
/// it expires after <see cref="Lifetime"/> and works once. A newer link or a successful reset makes older ones useless.
/// </summary>
public sealed class PasswordResetToken : Entity
{
    public const int HashLength = 64;

    /// <summary>Reset link lifetime (spec 5, approved defaults).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private PasswordResetToken()
    {
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static PasswordResetToken Issue(Guid userId, string tokenHash, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A user is required.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length != HashLength)
        {
            throw new ArgumentException("A SHA-256 hex hash is required.", nameof(tokenHash));
        }

        return new PasswordResetToken { UserId = userId, TokenHash = tokenHash, ExpiresAt = now.Add(Lifetime) };
    }

    public bool IsUsable(DateTimeOffset now) => UsedAt is null && now < ExpiresAt;

    /// <summary>Consumed by a reset, or withdrawn because a newer link was sent.</summary>
    public void MarkUsed(DateTimeOffset now) => UsedAt ??= now;
}

using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Identity;

/// <summary>
/// One-time code e-mailed to a user who lost their authenticator (self-service recovery). Only a hash is stored; the
/// code lives <see cref="Lifetime"/>, works once and allows <see cref="MaxAttempts"/> wrong guesses. A newer code
/// makes older ones useless.
/// </summary>
public sealed class EmailOtp : Entity
{
    public const int HashLength = 64;
    public const int MaxAttempts = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private EmailOtp()
    {
    }

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public static EmailOtp Issue(Guid userId, string codeHash, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A user is required.", nameof(userId));
        }

        if (string.IsNullOrWhiteSpace(codeHash) || codeHash.Length != HashLength)
        {
            throw new ArgumentException("A SHA-256 hex hash is required.", nameof(codeHash));
        }

        return new EmailOtp { UserId = userId, CodeHash = codeHash, ExpiresAt = now.Add(Lifetime) };
    }

    public bool IsUsable(DateTimeOffset now) => UsedAt is null && now < ExpiresAt && FailedAttempts < MaxAttempts;

    public void RegisterFailedAttempt() => FailedAttempts++;

    /// <summary>Consumed, or withdrawn because a newer code was sent.</summary>
    public void MarkUsed(DateTimeOffset now) => UsedAt ??= now;
}
namespace SolvoSky.Easm.Application.Authentication;

/// <summary>
/// Wrong passwords are counted per account <b>and</b> per client address (security audit 2026-12-14, X-112419ee17):
/// 5 wrong passwords block only that address for this account for 15 minutes, so a stranger who knows someone's e-mail
/// can no longer keep the real owner out. Guessing from many addresses stays limited by the CAPTCHA and the per-IP
/// sign-in window. Wrong authenticator or e-mail codes (which need the password first) still block the whole account.
/// </summary>
public interface IClientSignInThrottle
{
    /// <summary>True while this address is blocked for this account.</summary>
    ValueTask<bool> IsBlockedAsync(Guid userId, string? clientIp, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Counts a wrong password from this address; the 5th within 15 minutes blocks the address for 15 minutes.</summary>
    ValueTask RegisterFailureAsync(Guid userId, string? clientIp, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>A correct password from this address clears its count.</summary>
    ValueTask ResetAsync(Guid userId, string? clientIp, CancellationToken cancellationToken);
}

/// <summary>Limits of <see cref="IClientSignInThrottle"/>, the same as the account-wide throttle (SEC-AUTH-03).</summary>
public static class ClientSignInLimits
{
    public const int MaxFailures = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan BlockDuration = TimeSpan.FromMinutes(15);
}
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Identity;

// Ports implemented in Infrastructure (docs/foundation/01). Keeping them here lets use cases be unit-tested.

/// <summary>Reads and writes user accounts.</summary>
public interface IUserStore
{
    /// <summary>True when any account (any role, any status) already uses this normalised email.</summary>
    Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken cancellationToken);

    /// <summary>True when a Super Admin account exists that is not disabled.</summary>
    Task<bool> AnySuperAdminAsync(CancellationToken cancellationToken);

    void Add(User user);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public enum PasswordVerification
{
    Failed,
    Success,

    /// <summary>Correct, but hashed with older parameters – store a new hash.</summary>
    SuccessRehashNeeded,
}

/// <summary>Salted adaptive password hashing (SEC-AUTH-01). Used for permanent and temporary passwords.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    PasswordVerification Verify(string hash, string password);
}

public enum BreachCheckResult
{
    NotFound,
    Breached,

    /// <summary>The breach service could not be reached; the local rules still apply (SEC-AUTH-02).</summary>
    Unavailable,
}

/// <summary>Known breached passwords (Have I Been Pwned k-anonymity range API, FR-AUTH-16).</summary>
public interface IBreachedPasswordChecker
{
    Task<BreachCheckResult> CheckAsync(string password, CancellationToken cancellationToken);
}

/// <summary>Local list of very common passwords (always checked, works offline).</summary>
public interface ICommonPasswordList
{
    bool Contains(string password);
}

/// <summary>Typed reader for catalog.platform_settings (SRS FR-DYN-11).</summary>
public interface IPlatformSettings
{
    Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken);

    /// <summary>true/false setting; anything else (or a missing row) gives <paramref name="defaultValue"/>.</summary>
    Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken);

    /// <summary>Text setting; a missing or empty one gives <paramref name="defaultValue"/>.</summary>
    Task<string> GetStringAsync(string key, string defaultValue, CancellationToken cancellationToken);
}

/// <summary>Keys of platform settings used by identity features.</summary>
public static class IdentitySettingKeys
{
    public const string InvitationExpiryHours = "invitation.expiry-hours";
}
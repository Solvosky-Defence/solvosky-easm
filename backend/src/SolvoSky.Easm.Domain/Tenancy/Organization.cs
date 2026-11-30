using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Tenancy;

public enum OrganizationStatus
{
    Active,

    /// <summary>Users cannot sign in, scans stop (SRS FR-AUTH-08).</summary>
    Suspended,
}

/// <summary>
/// A customer organisation (tenant). Created only by a Super Admin. Subscription, allowances and modules
/// are added in Phase C (Admin Panel).
/// </summary>
public sealed class Organization : Entity
{
    public const int NameMaxLength = 150;

    private Organization()
    {
    }

    private Organization(string name)
    {
        Name = NormaliseName(name);
        Status = OrganizationStatus.Active;
    }

    public string Name { get; private set; } = string.Empty;

    public OrganizationStatus Status { get; private set; }

    public DateTimeOffset? SuspendedAt { get; private set; }

    public bool IsActive => Status == OrganizationStatus.Active;

    public static Organization Create(string name) => new(name);

    public void Suspend(DateTimeOffset now)
    {
        Status = OrganizationStatus.Suspended;
        SuspendedAt = now;
    }

    public void Reactivate()
    {
        Status = OrganizationStatus.Active;
        SuspendedAt = null;
    }

    private static string NormaliseName(string name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > NameMaxLength || value.Any(char.IsControl))
        {
            throw new ArgumentException($"Organisation name must be 1–{NameMaxLength} characters without control characters.", nameof(name));
        }

        return value;
    }
}
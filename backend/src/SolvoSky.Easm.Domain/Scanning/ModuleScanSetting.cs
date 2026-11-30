using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Scanning;

public enum ScanMode
{
    Manual,
    Auto,
}

/// <summary>
/// How one module scans one organisation (SRS FR-SCN-16, CPanel "Modules &amp; scan controls"):
/// manual or automatic, and when a scan was last requested. Scan jobs themselves arrive in Phase E.
/// </summary>
public sealed class ModuleScanSetting : Entity, ITenantOwned
{
    public const int ModuleCodeMaxLength = 50;

    private ModuleScanSetting()
    {
    }

    private ModuleScanSetting(Guid organizationId, string moduleCode)
    {
        OrganizationId = organizationId;
        ModuleCode = moduleCode;
        Mode = ScanMode.Manual;
    }

    public Guid OrganizationId { get; private set; }

    public string ModuleCode { get; private set; } = string.Empty;

    public ScanMode Mode { get; private set; }

    public DateTimeOffset? LastRequestedAt { get; private set; }

    public Guid? LastRequestedBy { get; private set; }

    public static ModuleScanSetting For(Guid organizationId, string moduleCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleCode);
        if (organizationId == Guid.Empty || moduleCode.Length > ModuleCodeMaxLength)
        {
            throw new ArgumentException("Invalid organisation or module.");
        }

        return new ModuleScanSetting(organizationId, moduleCode);
    }

    public void SetMode(ScanMode mode) => Mode = mode;

    public void RecordRequest(Guid? userId, DateTimeOffset now)
    {
        LastRequestedAt = now;
        LastRequestedBy = userId;
    }
}
namespace SolvoSky.Easm.Application.Common.Security;

/// <summary>The signed-in user. Implemented from the JWT in the API (Phase B); anonymous until then.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsSuperAdmin { get; }
}

/// <summary>
/// The organisation the current request or job works on. Org Admins/Analysts: from their token.
/// Super Admin: the organisation selected in the workspace (X-Organization-Id). Null = no organisation,
/// in which case tenant-owned data is not visible at all (deny by default).
/// </summary>
public interface ICurrentOrganization
{
    Guid? OrganizationId { get; }
}

/// <summary>
/// Network address of the client that sent the current request (after trusted-proxy processing), for the audit
/// log. Null outside a request (Worker jobs).
/// </summary>
public interface IClientAddress
{
    string? IpAddress { get; }
}
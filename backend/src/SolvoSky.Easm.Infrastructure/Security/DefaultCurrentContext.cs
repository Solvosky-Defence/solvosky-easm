using SolvoSky.Easm.Application.Common.Security;

namespace SolvoSky.Easm.Infrastructure.Security;

// Safe defaults until authentication exists (Phase B): nobody is signed in and no organisation is selected,
// so tenant-owned data is invisible and tenant-owned inserts fail. The API replaces these with
// token-based implementations; Worker jobs set the organisation explicitly per job.

internal sealed class AnonymousCurrentUser : ICurrentUser
{
    public Guid? UserId => null;

    public bool IsSuperAdmin => false;
}

internal sealed class NoCurrentOrganization : ICurrentOrganization
{
    public Guid? OrganizationId => null;
}

/// <summary>No request, no client address (Worker jobs). The API replaces this with the request's address.</summary>
internal sealed class NoClientAddress : IClientAddress
{
    public string? IpAddress => null;
}
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;

using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Api.Security;

/// <summary>
/// Requires a named permission (SRS FR-ROLE-05/07, SEC-AZ-01), e.g. <c>[RequirePermission(Permissions.WatchListView)]</c>.
/// The role → permission matrix is read from the database; code never checks role names.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute, IAuthorizationRequirementData
{
    public string Permission { get; } = permission;

    public IEnumerable<IAuthorizationRequirement> GetRequirements()
    {
        yield return new PermissionRequirement(Permission);
    }
}

internal sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>Grants a <see cref="PermissionRequirement"/> when the role in the validated token holds the permission.</summary>
internal sealed class PermissionAuthorizationHandler(IPermissionReader permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        // Only exact role names from our own tokens (Enum.TryParse would also accept numbers).
        var roleClaim = context.User.FindFirstValue(AppClaims.Role);
        if (context.User.Identity?.IsAuthenticated != true
            || roleClaim is null
            || !Enum.GetNames<UserRole>().Contains(roleClaim, StringComparer.Ordinal))
        {
            return;
        }

        var granted = await permissions.GetPermissionsAsync(Enum.Parse<UserRole>(roleClaim), CancellationToken.None);
        if (granted.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
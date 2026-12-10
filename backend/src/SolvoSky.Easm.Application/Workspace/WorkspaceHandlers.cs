using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Identity;

namespace SolvoSky.Easm.Application.Workspace;

/// <summary>
/// The signed-in user and their organisation for workspace use cases. The organisation always comes from the
/// token (SEC-AZ-03); a request without one (a Super Admin before workspace switching exists) is refused.
/// </summary>
public sealed class WorkspaceContext(ICurrentUser currentUser, ICurrentOrganization currentOrganization)
{
    public Guid UserId => currentUser.UserId ?? throw new ForbiddenException();

    public bool IsSuperAdmin => currentUser.IsSuperAdmin;

    public Guid? OrganizationId => currentOrganization.OrganizationId;

    public Guid RequireOrganizationId() =>
        currentOrganization.OrganizationId
        ?? throw new ForbiddenException("organization_required", "Open an organisation's workspace to see its data.");
}

/// <summary>
/// Module gate for workspace endpoints (SEC-AZ-06): a module outside the organisation's subscription is refused
/// by the API, not only hidden from the menu.
/// </summary>
public sealed class ModuleAccess(WorkspaceContext context, IWorkspaceQueries queries, GetModuleRegistryHandler registry)
{
    /// <summary>Modules the current user may open, in registry order (Super Admin: every visible module).</summary>
    public async Task<IReadOnlyList<ModuleDto>> GetAllowedModulesAsync(CancellationToken cancellationToken)
    {
        var modules = await registry.HandleAsync(cancellationToken);
        if (context.IsSuperAdmin && context.OrganizationId is null)
        {
            return modules;
        }

        var enabled = await queries.GetEnabledModulesAsync(context.RequireOrganizationId(), cancellationToken)
            ?? throw new ForbiddenException("organization_required", "Your organisation is not available.");
        var set = enabled.ToHashSet(StringComparer.Ordinal);
        return modules.Where(m => set.Contains(m.Code)).ToList();
    }

    public async Task<ModuleDto> EnsureEnabledAsync(string moduleCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(moduleCode);
        var code = moduleCode.Trim().ToLowerInvariant();
        var all = await registry.HandleAsync(cancellationToken);
        if (all.All(m => m.Code != code))
        {
            throw new NotFoundException("module");
        }

        var allowed = await GetAllowedModulesAsync(cancellationToken);
        return allowed.FirstOrDefault(m => m.Code == code)
            ?? throw new ForbiddenException("module_disabled", "This module is not part of your organisation's subscription.");
    }
}

/// <summary><c>GET /me</c>: user, organisation, enabled modules and effective permissions (SRS FR-ROLE-07).</summary>
public sealed class GetMeHandler(
    WorkspaceContext context,
    IWorkspaceQueries queries,
    IPermissionReader permissions,
    ModuleAccess moduleAccess,
    IClock clock,
    IPlatformSettings settings)
{
    public async Task<MeResponse> HandleAsync(CancellationToken cancellationToken)
    {
        var user = await queries.GetUserAsync(context.UserId, cancellationToken) ?? throw new NotFoundException("user");

        // Organisation users: their own organisation only (the token and the user record must agree).
        MeOrganizationDto? organization = null;
        if (user.Role != UserRole.SuperAdmin)
        {
            var organizationId = context.RequireOrganizationId();
            if (user.OrganizationId != organizationId)
            {
                throw new ForbiddenException();
            }

            organization = await queries.GetOrganizationAsync(organizationId, IstCalendar.Today(clock), cancellationToken)
                ?? throw new ForbiddenException("organization_required", "Your organisation is not available.");
        }

        var modules = await moduleAccess.GetAllowedModulesAsync(cancellationToken);
        var granted = await permissions.GetPermissionsAsync(user.Role, cancellationToken);

        return new MeResponse(
            new MeUserDto(user.Id, user.Reference, user.DisplayName, user.Email, user.Role),
            organization,
            modules.Select(m => m.Code).ToList(),
            granted.Order(StringComparer.Ordinal).ToList(),
            await settings.GetStringAsync(GeneralSettingKeys.TimeZone, DisplayTimeZones.Default, cancellationToken));
    }
}

public sealed class GetWorkspaceModulesHandler(ModuleAccess moduleAccess)
{
    public Task<IReadOnlyList<ModuleDto>> HandleAsync(CancellationToken cancellationToken) =>
        moduleAccess.GetAllowedModulesAsync(cancellationToken);
}

public sealed class GetWorkspaceModuleHandler(ModuleAccess moduleAccess)
{
    public Task<ModuleDto> HandleAsync(string moduleCode, CancellationToken cancellationToken) =>
        moduleAccess.EnsureEnabledAsync(moduleCode, cancellationToken);
}

/// <summary>Watch List (SRS FR-WL-01): the organisation's identifiers, read-only for organisation users.</summary>
public sealed class ListWatchListHandler(WorkspaceContext context, IWorkspaceQueries queries)
{
    public Task<PagedResult<WatchListItemDto>> HandleAsync(WatchListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        context.RequireOrganizationId();
        return queries.ListWatchListAsync(query, cancellationToken);
    }
}

public sealed class GetWatchListItemHandler(WorkspaceContext context, IWorkspaceQueries queries)
{
    /// <summary>Another organisation's identifier is "not found" (404), never 403 – no existence leak (SEC-AZ-05).</summary>
    public async Task<WatchListItemDto> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        return await queries.GetWatchListItemAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
    }
}
using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Persistence.Querying;

namespace SolvoSky.Easm.Infrastructure.Workspace;

/// <summary>
/// Role permissions from <c>catalog.role_permissions</c>, cached as reference data (1 h shared / 5 min local,
/// tag <c>ref:permissions</c>). Clear the tag when the matrix changes.
/// </summary>
internal sealed class PermissionReader(EasmDbContext db, IAppCache cache) : IPermissionReader
{
    public static readonly string CacheTag = CacheTags.Reference("permissions");

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(UserRole role, CancellationToken cancellationToken)
    {
        var codes = await cache.GetOrCreateAsync<string[]>(
            CacheKey.ForReference("permissions", "role", ("role", role.ToString())),
            async ct => await db.RolePermissions
                .AsNoTracking()
                .Where(r => r.Role == role)
                .Select(r => r.PermissionCode)
                .ToArrayAsync(ct),
            new CacheEntryOptions(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5), [CacheTag]),
            cancellationToken);
        return codes.ToHashSet(StringComparer.Ordinal);
    }
}

/// <summary>
/// Workspace reads. Tenant-owned tables are queried WITH the global tenant filter, so a user only ever sees rows
/// of the organisation in their token (SEC-AZ-04). Never call IgnoreQueryFilters() here.
/// </summary>
internal sealed class WorkspaceQueries(EasmDbContext db) : IWorkspaceQueries
{
    private const string DomainType = ScanModules.DomainType;
    private const string SubdomainType = ScanModules.SubdomainType;
    private const string IpAddressType = ScanModules.IpAddressType;

    public Task<MeUserRow?> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new MeUserRow(u.Id, u.Reference, u.DisplayName, u.Email, u.Role, u.OrganizationId))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<MeOrganizationDto?> GetOrganizationAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken)
    {
        var organization = await db.Organizations.AsNoTracking().SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
        if (organization is null)
        {
            return null;
        }

        // Root domain: the first verified domain identifier (tenant filter applies – same organisation).
        var rootDomain = await db.Identifiers
            .AsNoTracking()
            .Where(i => i.OrganizationId == organizationId && (i.TypeCode == DomainType || i.TypeCode == SubdomainType || i.TypeCode == IpAddressType))
            .OrderBy(i => i.Status == VerificationStatus.Verified ? 0 : 1)
            .ThenBy(i => i.TypeCode == DomainType ? 0 : i.TypeCode == SubdomainType ? 1 : 2)
            .ThenBy(i => i.CreatedAt)
            .Select(i => i.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return new MeOrganizationDto(
            organization.Id,
            organization.Reference,
            organization.Name,
            rootDomain,
            organization.Plan,
            organization.EffectiveSubscriptionStatus(today),
            organization.StartsOn,
            organization.EndsOn,
            organization.ScanningEnabled);
    }

    public async Task<IReadOnlyList<string>?> GetEnabledModulesAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var modules = await db.Organizations
            .AsNoTracking()
            .Where(o => o.Id == organizationId)
            .Select(o => o.Modules)
            .SingleOrDefaultAsync(cancellationToken);
        return modules;
    }

    public async Task<PagedResult<WatchListItemDto>> ListWatchListAsync(WatchListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        IQueryable<Identifier> source = db.Identifiers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = query.Type.Trim();
            source = source.Where(i => i.TypeCode == type);
        }

        if (query.Status is { } status)
        {
            source = source.Where(i => i.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(i => EF.Functions.ILike(i.Value, pattern, Like.EscapeCharacter));
        }

        var sort = SortSpec.Parse(query.Sort, WatchListQuery.SortFields, "type,value");
        var page = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken);
        List<WatchListItemDto> items = total <= page.Skip
            ? []
            : await source.ApplySort(sort, WatchListSort).Skip(page.Skip).Take(page.PageSize).Select(Row()).ToListAsync(cancellationToken);
        return new PagedResult<WatchListItemDto>(items, page.Page, page.PageSize, total);
    }

    public Task<WatchListItemDto?> GetWatchListItemAsync(Guid id, CancellationToken cancellationToken) =>
        db.Identifiers.AsNoTracking().Where(i => i.Id == id).Select(Row()).SingleOrDefaultAsync(cancellationToken);

    private Expression<Func<Identifier, WatchListItemDto>> Row() =>
        i => new WatchListItemDto(
            i.Id,
            i.TypeCode,
            db.IdentifierTypes.Where(t => t.Code == i.TypeCode).Select(t => t.Name).FirstOrDefault() ?? i.TypeCode,
            i.Value,
            i.Status,
            i.CreatedAt,
            i.ReviewedAt);

    private static readonly Dictionary<string, Expression<Func<Identifier, object?>>> WatchListSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["value"] = i => i.Value,
        ["type"] = i => i.TypeCode,
        ["status"] = i => i.Status,
        ["submittedAt"] = i => i.CreatedAt,
        ["id"] = i => i.Id,
    };
}
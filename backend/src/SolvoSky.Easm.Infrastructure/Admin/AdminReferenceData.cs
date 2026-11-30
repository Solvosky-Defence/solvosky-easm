using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>
/// Cached catalogue lookups used on every CPanel save and by the identifier-types endpoint (memory + Redis through
/// <see cref="IAppCache"/>). Values are cached as arrays so they serialise cleanly to Redis.
/// </summary>
internal sealed class AdminReferenceData(EasmDbContext db, IAppCache cache)
{
    public async Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync<IdentifierTypeRule[]>(
            AdminReferenceCache.IdentifierTypesKey,
            async ct => await db.IdentifierTypes
                .AsNoTracking()
                .Where(t => t.IsActive)
                .OrderBy(t => t.DisplayOrder)
                .Select(t => new IdentifierTypeRule(t.Code, t.Name, t.ValidationRule))
                .ToArrayAsync(ct),
            AdminReferenceCache.Options(AdminReferenceCache.IdentifierTypesTag),
            cancellationToken);

    public async Task<IReadOnlySet<string>> GetModuleCodesAsync(CancellationToken cancellationToken)
    {
        var codes = await cache.GetOrCreateAsync<string[]>(
            AdminReferenceCache.ModuleCodesKey,
            async ct => await db.ModuleDefinitions
                .AsNoTracking()
                .Where(m => m.Status != CatalogStatus.Hidden)
                .Select(m => m.Code)
                .ToArrayAsync(ct),
            AdminReferenceCache.Options(AdminReferenceCache.ModulesTag),
            cancellationToken);
        return codes.ToHashSet(StringComparer.Ordinal);
    }
}
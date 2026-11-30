using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Caching;

namespace SolvoSky.Easm.Application.Admin;

/// <summary>
/// Cache keys and tags for the reference data CPanel writes check against: identifier types (with their validation
/// rule) and subscribable module codes. Same lifetime as the module registry (1 h shared / 5 min local).
/// Whatever changes the catalogue must call <c>IAppCache.RemoveByTagAsync</c> with <see cref="IdentifierTypesTag"/>
/// or <see cref="ModulesTag"/>; after a migration that changes catalogue rows, clear Redis or wait for expiry.
/// Only non-secret catalogue data is cached here (docs/foundation/13-caching.md).
/// </summary>
public static class AdminReferenceCache
{
    public static readonly CacheKey IdentifierTypesKey = CacheKey.ForReference("identifier-types", "active-rules");

    public static readonly CacheKey ModuleCodesKey = CacheKey.ForReference("modules", "subscribable-codes");

    public static readonly string IdentifierTypesTag = CacheTags.Reference("identifier-types");

    /// <summary>Shared with the module registry, so one invalidation refreshes the sidebar and the CPanel checks.</summary>
    public static readonly string ModulesTag = GetModuleRegistryHandler.CacheTag;

    public static CacheEntryOptions Options(string tag) => new(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5), [tag]);
}
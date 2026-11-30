using SolvoSky.Easm.Application.Common.Caching;

namespace SolvoSky.Easm.Application.Catalog;

/// <summary>A result table column (SRS FR-DYN-15). <c>Kind</c> is camelCase, e.g. <c>monoStrong</c>.</summary>
public sealed record ColumnDto(string Key, string Header, string Kind, bool IsOptional, bool IsSortable);

public sealed record SubModuleDto(
    string Code,
    string Name,
    string RouteKey,
    string Status,
    int DisplayOrder,
    IReadOnlyList<ColumnDto> Columns);

public sealed record ModuleDto(
    string Code,
    string Name,
    string? Description,
    string IconKey,
    string RouteKey,
    string Status,
    int DisplayOrder,
    IReadOnlyList<SubModuleDto> SubModules);

/// <summary>Reads the module registry from the database (implemented in Infrastructure).</summary>
public interface IModuleRegistryReader
{
    /// <summary>All modules and sub-modules that are not Hidden, ordered by display order.</summary>
    Task<IReadOnlyList<ModuleDto>> GetVisibleModulesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Returns the module registry used to build the sidebar (SRS FR-DYN-01, FR-UI-05). Cached as reference data
/// (1 h shared / 5 min local) and invalidated with tag <c>ref:modules</c> when a module changes (Phase C).
/// Filtering by the organisation's enabled modules and the user's permissions is added in Phases B–D.
/// </summary>
public sealed class GetModuleRegistryHandler(IModuleRegistryReader reader, IAppCache cache)
{
    public static readonly CacheKey RegistryCacheKey = CacheKey.ForReference("modules", "registry");

    public static readonly string CacheTag = CacheTags.Reference("modules");

    public ValueTask<IReadOnlyList<ModuleDto>> HandleAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync<IReadOnlyList<ModuleDto>>(
            RegistryCacheKey,
            async ct => await reader.GetVisibleModulesAsync(ct),
            new CacheEntryOptions(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5), [CacheTag]),
            cancellationToken);
}
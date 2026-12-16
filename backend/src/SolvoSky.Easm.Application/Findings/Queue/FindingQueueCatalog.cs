using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary>
/// The modules the current user may see (the organisation's subscription) with their display names. Every queue
/// query is limited to these checks, so findings of a module outside the plan never appear.
/// </summary>
public sealed class FindingQueueCatalog
{
    private readonly Dictionary<string, ModuleDto> modules;

    public FindingQueueCatalog(IReadOnlyList<ModuleDto> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);
        Modules = allowed;
        modules = allowed.ToDictionary(m => m.Code, StringComparer.Ordinal);
        AllowedChecks = allowed
            .SelectMany(m => m.SubModules.Select(s => FindingQueueFilter.Check(m.Code, s.Code)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public IReadOnlyList<ModuleDto> Modules { get; }

    public IReadOnlyList<string> AllowedChecks { get; }

    public string ModuleName(string code) => modules.TryGetValue(code, out var module) ? module.Name : code;

    public string SubModuleName(string moduleCode, string subModuleCode) =>
        modules.TryGetValue(moduleCode, out var module)
            ? module.SubModules.FirstOrDefault(s => s.Code == subModuleCode)?.Name ?? subModuleCode
            : subModuleCode;

    /// <summary>Checks whose module or sub-module name contains <paramref name="search"/> (search by module name).</summary>
    public IReadOnlyList<string> ChecksNamed(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [];
        }

        var text = search.Trim();
        return Modules
            .SelectMany(m => m.SubModules
                .Where(s => m.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || s.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(s => FindingQueueFilter.Check(m.Code, s.Code)))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}

/// <summary>Gate of the Findings page: an organisation is selected (from the token) and the allowed modules are known.</summary>
public sealed class FindingQueueAccess(WorkspaceContext context, ModuleAccess moduleAccess)
{
    public Guid OrganizationId => context.RequireOrganizationId();

    public Guid UserId => context.UserId;

    public async Task<FindingQueueCatalog> CatalogAsync(CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        return new FindingQueueCatalog(await moduleAccess.GetAllowedModulesAsync(cancellationToken));
    }
}
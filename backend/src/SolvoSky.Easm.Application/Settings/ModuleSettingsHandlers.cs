using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Application.Settings;

// Modules tab (SRS FR-DYN-01): names, status and order of modules and sub-modules. Codes, icons and routes are fixed
// because code refers to them. Each change refreshes the cached registry, so the sidebar follows without a release.

public sealed class UpdateModuleRequestValidator : AbstractValidator<UpdateModuleRequest>
{
    public UpdateModuleRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(ModuleDefinition.NameMaxLength);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.SubModules).NotNull();
        RuleFor(x => x.SubModules).Must(s => s is null || (s.Count <= 50 && s.All(i => i is not null))).WithMessage("The list of sub-modules is not valid.");
        RuleForEach(x => x.SubModules).ChildRules(s =>
        {
            s.RuleFor(x => x.Code).NotEmpty().SafeText(64);
            s.RuleFor(x => x.Name).NotEmpty().SafeText(ModuleDefinition.NameMaxLength);
            s.RuleFor(x => x.Status).IsInEnum();
        });
    }
}

public sealed class ReorderModulesRequestValidator : AbstractValidator<ReorderModulesRequest>
{
    public ReorderModulesRequestValidator()
    {
        RuleFor(x => x.Codes).NotEmpty().WithMessage("Send the modules in their new order.");
        RuleFor(x => x.Codes).Must(c => c is null || c.Count <= 100).WithMessage("Too many modules.");
    }
}

public sealed class GetModuleSettingsHandler(ISettingsStore settings, SettingsEditor editor)
{
    public async Task<ModuleSettingsListDto> HandleAsync(CancellationToken cancellationToken)
    {
        var modules = await settings.GetModulesAsync(cancellationToken);
        var rows = modules.Cast<Entity>().Concat(modules.SelectMany(m => m.SubModules));

        return new ModuleSettingsListDto(
            modules
                .OrderBy(m => m.DisplayOrder)
                .Select(m => new ModuleSettingsDto(
                    m.Code,
                    m.Name,
                    m.IconKey,
                    m.Status,
                    ScanModules.IsScannable(m.Code),
                    m.SubModules
                        .OrderBy(s => s.DisplayOrder)
                        .Select(s => new SubModuleSettingsDto(s.Code, s.Name, s.Status, ModuleRules.HasScanner(m.Code, s.Code)))
                        .ToList()))
                .ToList(),
            await editor.LastChangeAsync(rows, cancellationToken));
    }
}

internal static class ModuleRules
{
    public static bool HasScanner(string moduleCode, string subModuleCode) => ScanModules.SubModulesOf(moduleCode).Contains(subModuleCode);

    /// <summary>
    /// A page without a scanner can never show results, so it cannot be switched to Active or Beta. Only a change of
    /// status is checked: pages of a "Coming soon" module may already be Active in the catalogue.
    /// </summary>
    public static void EnsureStatusAllowed(string name, CatalogStatus before, CatalogStatus after, bool hasScanner)
    {
        if (before != after && !hasScanner && after is (CatalogStatus.Active or CatalogStatus.Beta))
        {
            throw new BusinessRuleException(
                "module_without_scanner",
                "Module not ready",
                $"{name} has no scanner yet, so it can only be Coming soon or Hidden.");
        }
    }

    public static string Label(CatalogStatus status) => status == CatalogStatus.ComingSoon ? "Coming soon" : status.ToString();
}

public sealed class UpdateModuleHandler(
    ISettingsStore settings,
    IAdminStore store,
    AdminContext context,
    IAppCache cache,
    GetModuleSettingsHandler read)
{
    public async Task<ModuleSettingsListDto> HandleAsync(string moduleCode, UpdateModuleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(moduleCode);
        ArgumentNullException.ThrowIfNull(request);

        var modules = await settings.GetModulesAsync(cancellationToken);
        var module = modules.SingleOrDefault(m => m.Code == moduleCode) ?? throw new NotFoundException("module");
        var name = request.Name.Trim();
        if (modules.Any(m => m != module && string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictException("module_name_taken", "Another module already has this name.");
        }

        var subModules = module.SubModules.ToDictionary(s => s.Code, StringComparer.Ordinal);
        if (request.SubModules.Count != subModules.Count
            || request.SubModules.Select(s => s.Code).Distinct(StringComparer.Ordinal).Count() != subModules.Count
            || request.SubModules.Any(s => !subModules.ContainsKey(s.Code)))
        {
            throw new ConflictException("modules_changed", "The module list has changed. Reload the page and try again.");
        }

        // Check everything first, then change.
        ModuleRules.EnsureStatusAllowed(name, module.Status, request.Status, ScanModules.IsScannable(module.Code));
        foreach (var input in request.SubModules)
        {
            ModuleRules.EnsureStatusAllowed(input.Name.Trim(), subModules[input.Code].Status, input.Status, ModuleRules.HasScanner(module.Code, input.Code));
        }

        var changes = new List<string>();
        Describe(changes, module.Name, name, module.Status, request.Status);
        module.Update(name, request.Status);

        var orderBefore = module.SubModules.OrderBy(s => s.DisplayOrder).Select(s => s.Code).ToList();
        var reordered = !orderBefore.SequenceEqual(request.SubModules.Select(s => s.Code), StringComparer.Ordinal);
        for (var i = 0; i < request.SubModules.Count; i++)
        {
            var input = request.SubModules[i];
            var subModule = subModules[input.Code];
            Describe(changes, subModule.Name, input.Name.Trim(), subModule.Status, input.Status);
            subModule.Update(input.Name, input.Status, reordered ? (i + 1) * 10 : subModule.DisplayOrder);
        }

        if (reordered)
        {
            changes.Add($"{name} pages in a new order: {string.Join(", ", request.SubModules.Select(s => s.Name.Trim()))}");
        }

        foreach (var change in changes)
        {
            context.Audit(null, "module.changed", $"Module changed: {change}", "module", module.Id);
        }

        if (changes.Count > 0)
        {
            await store.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(AdminReferenceCache.ModulesTag, cancellationToken);
        }

        return await read.HandleAsync(cancellationToken);
    }

    private static void Describe(List<string> changes, string nameBefore, string nameAfter, CatalogStatus statusBefore, CatalogStatus statusAfter)
    {
        if (nameBefore != nameAfter)
        {
            changes.Add($"name {nameBefore} → {nameAfter}");
        }

        if (statusBefore != statusAfter)
        {
            changes.Add($"{nameAfter}: {ModuleRules.Label(statusBefore)} → {ModuleRules.Label(statusAfter)}");
        }
    }
}

public sealed class ReorderModulesHandler(
    ISettingsStore settings,
    IAdminStore store,
    AdminContext context,
    IAppCache cache,
    GetModuleSettingsHandler read)
{
    public async Task<ModuleSettingsListDto> HandleAsync(ReorderModulesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = (await settings.GetModulesAsync(cancellationToken)).ToDictionary(m => m.Code, StringComparer.Ordinal);
        if (request.Codes.Count != modules.Count
            || request.Codes.Distinct(StringComparer.Ordinal).Count() != modules.Count
            || request.Codes.Any(c => c is null || !modules.ContainsKey(c)))
        {
            throw new ConflictException("modules_changed", "The module list has changed. Reload the page and try again.");
        }

        var before = modules.Values.OrderBy(m => m.DisplayOrder).Select(m => m.Code);
        if (!before.SequenceEqual(request.Codes, StringComparer.Ordinal))
        {
            for (var i = 0; i < request.Codes.Count; i++)
            {
                modules[request.Codes[i]].MoveTo((i + 1) * 10);
            }

            context.Audit(null, "module.reordered", $"Module order changed: {string.Join(", ", request.Codes.Select(c => modules[c].Name))}", "module");
            await store.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(AdminReferenceCache.ModulesTag, cancellationToken);
        }

        return await read.HandleAsync(cancellationToken);
    }
}
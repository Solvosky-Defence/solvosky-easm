using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Catalog;

namespace SolvoSky.Easm.Application.Settings;

// Identifier types tab (SRS FR-DYN-04): label, order and whether new identifiers of a type can be added. Existing
// identifiers are never touched: they keep their type, stay in the Watch List and are still scanned.

public sealed class UpdateIdentifierTypesRequestValidator : AbstractValidator<UpdateIdentifierTypesRequest>
{
    public UpdateIdentifierTypesRequestValidator()
    {
        RuleFor(x => x.Types).NotEmpty().WithMessage("Send the identifier types.");
        RuleFor(x => x.Types).Must(t => t is null || (t.Count <= 100 && t.All(i => i is not null))).WithMessage("The list of identifier types is not valid.");
        RuleFor(x => x.Types).Must(t => t is null || t.Any(i => i is { IsActive: true })).WithMessage("At least one identifier type must stay on.");
        RuleForEach(x => x.Types).ChildRules(t =>
        {
            t.RuleFor(x => x.Code).NotEmpty().SafeText(64);
            t.RuleFor(x => x.Name).NotEmpty().SafeText(ModuleDefinition.NameMaxLength);
        });
    }
}

public sealed class GetIdentifierTypeSettingsHandler(ISettingsStore settings, SettingsEditor editor)
{
    public async Task<IdentifierTypeSettingsListDto> HandleAsync(CancellationToken cancellationToken)
    {
        var types = await settings.GetIdentifierTypesAsync(cancellationToken);
        var inUse = await settings.CountIdentifiersByTypeAsync(cancellationToken);
        return new IdentifierTypeSettingsListDto(
            types
                .OrderBy(t => t.DisplayOrder)
                .Select(t => new IdentifierTypeSettingsDto(t.Code, t.Name, t.ValidationRule, t.IsActive, inUse.TryGetValue(t.Code, out var count) ? count : 0))
                .ToList(),
            await editor.LastChangeAsync(types, cancellationToken));
    }
}

public sealed class UpdateIdentifierTypesHandler(
    ISettingsStore settings,
    IAdminStore store,
    AdminContext context,
    IAppCache cache,
    GetIdentifierTypeSettingsHandler read)
{
    public async Task<IdentifierTypeSettingsListDto> HandleAsync(UpdateIdentifierTypesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var types = (await settings.GetIdentifierTypesAsync(cancellationToken)).ToDictionary(t => t.Code, StringComparer.Ordinal);
        if (request.Types.Count != types.Count
            || request.Types.Select(t => t.Code).Distinct(StringComparer.Ordinal).Count() != types.Count
            || request.Types.Any(t => !types.ContainsKey(t.Code)))
        {
            throw new ConflictException("identifier_types_changed", "The list of identifier types has changed. Reload the page and try again.");
        }

        if (request.Types.Select(t => t.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != request.Types.Count)
        {
            throw new ConflictException("identifier_type_name_taken", "Two identifier types have the same name.");
        }

        var changes = new List<string>();
        var reordered = !types.Values.OrderBy(t => t.DisplayOrder).Select(t => t.Code).SequenceEqual(request.Types.Select(t => t.Code), StringComparer.Ordinal);
        for (var i = 0; i < request.Types.Count; i++)
        {
            var input = request.Types[i];
            var type = types[input.Code];
            var name = input.Name.Trim();
            if (type.Name != name)
            {
                changes.Add($"name {type.Name} → {name}");
            }

            if (type.IsActive != input.IsActive)
            {
                changes.Add($"{name}: {OnOff(type.IsActive)} → {OnOff(input.IsActive)}");
            }

            type.Update(name, input.IsActive, reordered ? (i + 1) * 10 : type.DisplayOrder);
        }

        if (reordered)
        {
            changes.Add($"new order: {string.Join(", ", request.Types.Select(t => t.Name.Trim()))}");
        }

        foreach (var change in changes)
        {
            context.Audit(null, "identifier-type.changed", $"Identifier type changed: {change}", "identifier-type");
        }

        if (changes.Count > 0)
        {
            await store.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(AdminReferenceCache.IdentifierTypesTag, cancellationToken);
        }

        return await read.HandleAsync(cancellationToken);
    }

    private static string OnOff(bool value) => value ? "on" : "off";
}
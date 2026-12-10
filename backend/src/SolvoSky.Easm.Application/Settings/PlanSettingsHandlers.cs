using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Settings;

// Plans tab (SRS FR-DYN-02, FR-ADM-SUB-02): what a new organisation gets with each plan. Organisations that already
// exist keep their own allowances and modules.

/// <summary>The settings of one plan. The plans themselves are fixed; only their defaults can be changed.</summary>
public sealed class PlanDefinition
{
    /// <summary>Stored when no module is preselected (a setting value is never empty).</summary>
    private const string NoModules = "none";

    private PlanDefinition(PlanTier plan)
    {
        var key = $"plan.{plan.ToString().ToLowerInvariant()}";
        var builtIn = PlanDefaults.For(plan);

        Plan = plan;
        OrgAdmins = new SettingDefinition($"{key}.org-admins", $"{plan} plan, Org Admins", SettingValueType.Integer, "Org Admins a new organisation may have.", 1, Allowances.Max);
        Analysts = new SettingDefinition($"{key}.analysts", $"{plan} plan, Analysts", SettingValueType.Integer, "Security Analysts a new organisation may have.", 0, Allowances.Max);
        Identifiers = new SettingDefinition($"{key}.identifiers", $"{plan} plan, identifiers", SettingValueType.Integer, "Identifiers a new organisation may have.", 1, Allowances.Max);
        Modules = new SettingDefinition($"{key}.modules", $"{plan} plan, modules", SettingValueType.String, "Modules selected for a new organisation (codes, comma-separated).");
        Defaults = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [OrgAdmins.Key] = SettingText.Of(builtIn.OrgAdmins),
            [Analysts.Key] = SettingText.Of(builtIn.Analysts),
            [Identifiers.Key] = SettingText.Of(builtIn.Identifiers),
            [Modules.Key] = NoModules,
        };
    }

    public static IReadOnlyList<PlanDefinition> All { get; } = Enum.GetValues<PlanTier>().Select(p => new PlanDefinition(p)).ToList();

    public PlanTier Plan { get; }

    public SettingDefinition OrgAdmins { get; }

    public SettingDefinition Analysts { get; }

    public SettingDefinition Identifiers { get; }

    public SettingDefinition Modules { get; }

    public IReadOnlyDictionary<string, string> Defaults { get; }

    public IReadOnlyList<SettingDefinition> Settings => [OrgAdmins, Analysts, Identifiers, Modules];

    public static PlanDefinition For(PlanTier plan) => All.Single(p => p.Plan == plan);

    /// <summary>Allowances of a new organisation when the request names none.</summary>
    public async Task<Allowances> AllowancesAsync(IPlatformSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var builtIn = PlanDefaults.For(Plan);
        return new Allowances(
            await ReadAsync(OrgAdmins, builtIn.OrgAdmins),
            await ReadAsync(Analysts, builtIn.Analysts),
            await ReadAsync(Identifiers, builtIn.Identifiers));

        async Task<int> ReadAsync(SettingDefinition definition, int fallback) =>
            Math.Clamp(await settings.GetIntAsync(definition.Key, fallback, cancellationToken), definition.Min, definition.Max);
    }

    public static string ModulesText(IReadOnlyCollection<string> codes) => codes.Count == 0 ? NoModules : string.Join(',', codes);

    public static IReadOnlyList<string> ModuleCodes(string text) =>
        text == NoModules ? [] : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed class UpdatePlanRequestValidator : AbstractValidator<UpdatePlanRequest>
{
    public UpdatePlanRequestValidator()
    {
        RuleFor(x => x.OrgAdmins).InclusiveBetween(1, Allowances.Max).WithMessage(AdminRules.AllowancesMessage);
        RuleFor(x => x.Analysts).InclusiveBetween(0, Allowances.Max).WithMessage(AdminRules.AllowancesMessage);
        RuleFor(x => x.Identifiers).InclusiveBetween(1, Allowances.Max).WithMessage(AdminRules.AllowancesMessage);
        RuleFor(x => x.Modules).NotNull();
        RuleFor(x => x.Modules).Must(AdminRules.ValidModules).WithMessage(AdminRules.ModulesMessage);
    }
}

public sealed class GetPlanSettingsHandler(SettingsEditor editor)
{
    public async Task<PlanSettingsListDto> HandleAsync(CancellationToken cancellationToken)
    {
        var definitions = PlanDefinition.All.SelectMany(p => p.Settings).ToList();
        var defaults = PlanDefinition.All.SelectMany(p => p.Defaults).ToDictionary(d => d.Key, d => d.Value, StringComparer.Ordinal);
        var (values, lastChange) = await editor.LoadAsync(definitions, defaults, cancellationToken);

        return new PlanSettingsListDto(
            PlanDefinition.All
                .Select(p => new PlanSettingsDto(
                    p.Plan,
                    values.Number(p.OrgAdmins),
                    values.Number(p.Analysts),
                    values.Number(p.Identifiers),
                    PlanDefinition.ModuleCodes(values.Text(p.Modules))))
                .ToList(),
            lastChange);
    }
}

public sealed class UpdatePlanHandler(ISettingsStore settings, SettingsEditor editor, GetPlanSettingsHandler read)
{
    public async Task<PlanSettingsListDto> HandleAsync(PlanTier plan, UpdatePlanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Catalogue order, without duplicates: the same selection is always stored the same way.
        var catalogue = (await settings.GetModulesAsync(cancellationToken)).Select(m => m.Code).ToList();
        var requested = request.Modules.Select(m => m.Trim().ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        if (requested.Any(m => !catalogue.Contains(m)))
        {
            throw new BusinessRuleException("invalid_module", "Unknown module", "One or more selected modules do not exist in the module catalogue.");
        }

        var definition = PlanDefinition.For(plan);
        await editor.SaveAsync(
            [
                (definition.OrgAdmins, SettingText.Of(request.OrgAdmins)),
                (definition.Analysts, SettingText.Of(request.Analysts)),
                (definition.Identifiers, SettingText.Of(request.Identifiers)),
                (definition.Modules, PlanDefinition.ModulesText(catalogue.Where(requested.Contains).ToList())),
            ],
            definition.Defaults,
            cancellationToken);
        return await read.HandleAsync(cancellationToken);
    }
}
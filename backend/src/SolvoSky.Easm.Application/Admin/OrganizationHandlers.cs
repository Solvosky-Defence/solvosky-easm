using System.Globalization;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Admin;

// Organisations, subscriptions and module scan controls (SRS 4.2, 4.5, FR-SCN-16).

public sealed record IdentifierInput(string Type, string Value);

public sealed record FirstAdminInput(string Name, string Email);

public sealed record CreateOrganizationRequest(
    string Name,
    PlanTier Plan,
    AllowancesDto? Allowances,
    SubscriptionTerm Term,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    decimal Amount,
    IReadOnlyList<string> Modules,
    IReadOnlyList<IdentifierInput>? Identifiers,
    FirstAdminInput? FirstAdmin);

public sealed record CreateOrganizationResult(Guid Id, string Reference, InvitationResult? FirstAdmin);

public sealed record UpdateOrganizationRequest(string Name, DateOnly OnboardedOn, IReadOnlyList<string> Modules, AllowancesDto Allowances);

public sealed record ChangeSubscriptionRequest(
    PlanTier Plan,
    IReadOnlyList<string> Modules,
    SubscriptionTerm Term,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    decimal Amount,
    SubscriptionStatus Status);

/// <param name="KeepPackage">True = same plan and modules; false = use <paramref name="Plan"/> and <paramref name="Modules"/>.</param>
public sealed record RenewSubscriptionRequest(
    bool KeepPackage,
    PlanTier? Plan,
    IReadOnlyList<string>? Modules,
    SubscriptionTerm Term,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    decimal Amount);

public sealed record SetScanModeRequest(ScanMode Mode);

// ── Validators (input shape; business rules are checked in the handlers) ─────────────────────────────

internal static class AdminRules
{
    public const string ModulesMessage = "Choose at most 50 valid modules.";

    public static bool ValidModules(IReadOnlyList<string>? modules) =>
        modules is null || (modules.Count <= Organization.MaxModules && modules.All(c => !string.IsNullOrWhiteSpace(c) && c.Length <= Organization.ModuleCodeMaxLength));

    public static bool ValidAllowances(AllowancesDto? a) =>
        a is null || new Allowances(a.OrgAdmins, a.Analysts, a.Identifiers).IsValid;

    public const string AllowancesMessage = "Allowances must be whole numbers: at least 1 Org Admin and 1 identifier, at most 100,000 each.";
}

public sealed class CreateOrganizationRequestValidator : AbstractValidator<CreateOrganizationRequest>
{
    public CreateOrganizationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(Organization.NameMaxLength);
        RuleFor(x => x.Plan).IsInEnum();
        RuleFor(x => x.Term).IsInEnum();
        RuleFor(x => x.EndsOn).NotNull().When(x => x.Term == SubscriptionTerm.Custom).WithMessage("Custom dates need an end date.");
        RuleFor(x => x.Amount).InclusiveBetween(0, SubscriptionTerms.MaxAmount).PrecisionScale(14, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Modules).NotEmpty().WithMessage("Select at least one module.");
        RuleFor(x => x.Modules).Must(AdminRules.ValidModules).WithMessage(AdminRules.ModulesMessage);
        RuleFor(x => x.Allowances).Must(AdminRules.ValidAllowances).WithMessage(AdminRules.AllowancesMessage);
        RuleFor(x => x.Identifiers).Must(i => i is null || i.Count <= 1000).WithMessage("Add at most 1,000 identifiers at once.");
        RuleForEach(x => x.Identifiers).ChildRules(i =>
        {
            i.RuleFor(x => x.Type).NotEmpty().SafeText(50);
            i.RuleFor(x => x.Value).NotEmpty().MaximumLength(300);
        });
        RuleFor(x => x.FirstAdmin).ChildRules(a =>
        {
            a.RuleFor(x => x!.Name).NotEmpty().SafeText(100);
            a.RuleFor(x => x!.Email).NotEmpty().MaximumLength(254);
        }).When(x => x.FirstAdmin is not null);
    }
}

public sealed class UpdateOrganizationRequestValidator : AbstractValidator<UpdateOrganizationRequest>
{
    public UpdateOrganizationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().SafeText(Organization.NameMaxLength);
        RuleFor(x => x.Modules).NotEmpty().WithMessage("Select at least one module.");
        RuleFor(x => x.Modules).Must(AdminRules.ValidModules).WithMessage(AdminRules.ModulesMessage);
        RuleFor(x => x.Allowances).NotNull();
        RuleFor(x => x.Allowances).Must(AdminRules.ValidAllowances).WithMessage(AdminRules.AllowancesMessage);
    }
}

public sealed class ChangeSubscriptionRequestValidator : AbstractValidator<ChangeSubscriptionRequest>
{
    public ChangeSubscriptionRequestValidator()
    {
        RuleFor(x => x.Plan).IsInEnum();
        RuleFor(x => x.Term).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.EndsOn).NotNull().When(x => x.Term == SubscriptionTerm.Custom).WithMessage("Custom dates need an end date.");
        RuleFor(x => x.Amount).InclusiveBetween(0, SubscriptionTerms.MaxAmount).PrecisionScale(14, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Modules).NotEmpty().WithMessage("Select at least one module.");
        RuleFor(x => x.Modules).Must(AdminRules.ValidModules).WithMessage(AdminRules.ModulesMessage);
    }
}

public sealed class RenewSubscriptionRequestValidator : AbstractValidator<RenewSubscriptionRequest>
{
    public RenewSubscriptionRequestValidator()
    {
        RuleFor(x => x.Term).IsInEnum();
        RuleFor(x => x.Plan).NotNull().IsInEnum().When(x => !x.KeepPackage);
        RuleFor(x => x.Modules).NotEmpty().When(x => !x.KeepPackage).WithMessage("Select at least one module.");
        RuleFor(x => x.Modules).Must(AdminRules.ValidModules).WithMessage(AdminRules.ModulesMessage);
        RuleFor(x => x.EndsOn).NotNull().When(x => x.Term == SubscriptionTerm.Custom).WithMessage("Custom dates need an end date.");
        RuleFor(x => x.Amount).InclusiveBetween(0, SubscriptionTerms.MaxAmount).PrecisionScale(14, 2, ignoreTrailingZeros: true);
    }
}

public sealed class SetScanModeRequestValidator : AbstractValidator<SetScanModeRequest>
{
    public SetScanModeRequestValidator() => RuleFor(x => x.Mode).IsInEnum();
}

// ── Shared checks ─────────────────────────────────────────────────────────────────────────────────────

internal static class OrganizationChecks
{
    public static async Task<Organization> LoadAsync(IAdminStore store, Guid id, CancellationToken cancellationToken) =>
        await store.FindOrganizationAsync(id, cancellationToken) ?? throw new NotFoundException("organization");

    /// <summary>Current length of a free trial (Platform settings → General).</summary>
    public static async Task<int> TrialDaysAsync(IPlatformSettings settings, CancellationToken cancellationToken) =>
        Math.Clamp(
            await settings.GetIntAsync(GeneralSettingKeys.TrialDays, SubscriptionTerms.TrialDays, cancellationToken),
            1,
            SubscriptionTerms.MaxTrialDays);

    public static SubscriptionTerms Terms(PlanTier plan, SubscriptionTerm term, DateOnly start, DateOnly? end, decimal amount, int trialDays)
    {
        var endsOn = term == SubscriptionTerm.Custom ? end!.Value : SubscriptionTerms.EndFor(start, term, trialDays);
        var terms = new SubscriptionTerms(plan, term, start, endsOn, amount);
        return terms.Problem() is { } problem
            ? throw new BusinessRuleException("invalid_subscription", "Invalid subscription", problem)
            : terms;
    }

    /// <param name="current">
    /// Modules the organisation already has. They stay allowed when a module is hidden in Platform settings, so
    /// hiding one never blocks editing the organisations that use it.
    /// </param>
    public static async Task<List<string>> ModulesAsync(
        IAdminStore store,
        IReadOnlyList<string> requested,
        IReadOnlyCollection<string> current,
        CancellationToken cancellationToken)
    {
        var known = await store.GetModuleCodesAsync(cancellationToken);
        var modules = requested.Select(m => m.Trim().ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToList();
        if (modules.Count == 0 || modules.Any(m => !known.Contains(m) && !current.Contains(m)))
        {
            throw new BusinessRuleException("invalid_module", "Unknown module", "One or more selected modules do not exist in the module catalogue.");
        }

        return modules;
    }

    public static async Task EnsureNameFreeAsync(IAdminStore store, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await store.OrganizationNameExistsAsync(name.Trim(), exceptId, cancellationToken))
        {
            throw new ConflictException("organization_name_taken", "An organization with this name already exists.");
        }
    }

    /// <summary>Validates identifiers against the catalogue rules, removes duplicates, checks the allowance.</summary>
    public static async Task<List<(string TypeCode, string Value)>> IdentifiersAsync(
        IAdminStore store,
        IReadOnlyList<IdentifierInput> items,
        IReadOnlySet<string> existingKeys,
        int remainingAllowance,
        CancellationToken cancellationToken)
    {
        var types = (await store.GetIdentifierTypesAsync(cancellationToken)).ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);
        var result = new List<(string, string)>();
        var seen = new HashSet<string>(existingKeys, StringComparer.Ordinal);
        var errors = new List<string>();

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!types.TryGetValue(item.Type.Trim(), out var type))
            {
                errors.Add($"Item {i + 1}: unknown identifier type.");
                continue;
            }

            if (!IdentifierRules.TryNormalize(type.ValidationRule, item.Value, out var value, out var error))
            {
                errors.Add($"Item {i + 1} ({type.Name}): {error}");
                continue;
            }

            if (!seen.Add($"{type.Code}|{value}"))
            {
                errors.Add($"Item {i + 1} ({type.Name}): already registered for this organization.");
                continue;
            }

            result.Add((type.Code, value));
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors.Take(20).Select(e => new FluentValidation.Results.ValidationFailure("identifiers", e)));
        }

        if (result.Count > remainingAllowance)
        {
            throw new BusinessRuleException(
                "identifier_allowance_reached",
                "Identifier allowance reached",
                $"Only {Math.Max(0, remainingAllowance)} more identifiers fit this organization's allowance.");
        }

        return result;
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────────────────────────────

/// <summary>One-form onboarding (SRS FR-ADM-ORG-03): organisation, subscription, modules, allowances, identifiers, first Org Admin.</summary>
public sealed class CreateOrganizationHandler(
    IAdminStore store,
    AdminContext context,
    UserInvitations invitations,
    IdentifierOnboarding onboarding,
    IPlatformSettings settings)
{
    public async Task<CreateOrganizationResult> HandleAsync(CreateOrganizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = context.Today;

        await OrganizationChecks.EnsureNameFreeAsync(store, request.Name, null, cancellationToken);
        var modules = await OrganizationChecks.ModulesAsync(store, request.Modules, [], cancellationToken);
        var trialDays = await OrganizationChecks.TrialDaysAsync(settings, cancellationToken);
        var terms = OrganizationChecks.Terms(request.Plan, request.Term, request.StartsOn, request.EndsOn, request.Amount, trialDays);
        var allowances = request.Allowances is { } a
            ? new Allowances(a.OrgAdmins, a.Analysts, a.Identifiers)
            : await PlanDefinition.For(request.Plan).AllowancesAsync(settings, cancellationToken);
        var identifiers = await OrganizationChecks.IdentifiersAsync(
            store, request.Identifiers ?? [], new HashSet<string>(), allowances.Identifiers, cancellationToken);

        var reference = await store.NextReferenceAsync(ReferenceKind.Organization, today.Year, cancellationToken);
        var organization = Organization.Create(reference, request.Name, today, allowances, terms, modules);
        store.Add(organization);
        store.Add(SubscriptionEvent.Snapshot(organization, SubscriptionAction.Created, context.Now));

        var added = await onboarding.AddAsync(organization.Id, identifiers, cancellationToken);

        context.Audit(
            organization.Id,
            "organization.created",
            $"Organization created: {organization.Name} ({organization.Plan}, {terms.Term}, until {terms.EndsOn:yyyy-MM-dd}) with {identifiers.Count} identifiers ({IdentifierOnboarding.Describe(added)})",
            "organization",
            organization.Id);

        InvitationResult? firstAdmin = null;
        if (request.FirstAdmin is { } admin)
        {
            firstAdmin = await invitations.InviteAsync(organization, admin.Name, admin.Email, UserRole.OrgAdmin, new OrganizationUsage(0, 0, 0), cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);

        // First data without waiting for anyone: every scannable module in the plan starts its first scan now.
        await onboarding.QueueFirstScansAsync(organization, added, cancellationToken);
        return new CreateOrganizationResult(organization.Id, reference, firstAdmin);
    }
}

public sealed class UpdateOrganizationHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, UpdateOrganizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);

        await OrganizationChecks.EnsureNameFreeAsync(store, request.Name, id, cancellationToken);
        if (request.OnboardedOn > context.Today)
        {
            throw new BusinessRuleException("invalid_date", "Invalid date", "The onboarded date cannot be in the future.");
        }

        var modules = await OrganizationChecks.ModulesAsync(store, request.Modules, organization.Modules, cancellationToken);
        var usage = await store.GetUsageAsync(id, cancellationToken);
        var allowances = new Allowances(request.Allowances.OrgAdmins, request.Allowances.Analysts, request.Allowances.Identifiers);
        if (allowances.OrgAdmins < usage.OrgAdmins || allowances.Analysts < usage.Analysts || allowances.Identifiers < usage.Identifiers)
        {
            throw new BusinessRuleException(
                "allowance_below_usage",
                "Allowance below usage",
                $"Current usage is {usage.OrgAdmins} Org Admins, {usage.Analysts} Analysts and {usage.Identifiers} identifiers. Allowances cannot be lower.");
        }

        var oldName = organization.Name;
        organization.Rename(request.Name);
        organization.SetOnboardedOn(request.OnboardedOn, context.Today);
        var modulesChanged = organization.SetModules(modules);
        var allowancesChanged = organization.SetAllowances(allowances, usage.OrgAdmins, usage.Analysts, usage.Identifiers);

        if (modulesChanged)
        {
            store.Add(SubscriptionEvent.Snapshot(organization, SubscriptionAction.ModulesChanged, context.Now));
        }

        if (allowancesChanged)
        {
            store.Add(SubscriptionEvent.Snapshot(organization, SubscriptionAction.AllowancesChanged, context.Now));
        }

        var changes = new List<string>();
        if (oldName != organization.Name)
        {
            changes.Add($"renamed from {oldName}");
        }

        if (modulesChanged)
        {
            changes.Add($"modules: {string.Join(", ", organization.Modules)}");
        }

        if (allowancesChanged)
        {
            changes.Add(string.Create(CultureInfo.InvariantCulture, $"allowances: {allowances.OrgAdmins} admins, {allowances.Analysts} analysts, {allowances.Identifiers} identifiers"));
        }

        context.Audit(id, "organization.updated", $"Organization updated: {organization.Name}{(changes.Count > 0 ? " – " + string.Join("; ", changes) : string.Empty)}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Suspending blocks sign-in for the organisation's users and stops scans (SRS FR-ADM-ORG-05).</summary>
public sealed class SetOrganizationSuspendedHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, bool suspend, CancellationToken cancellationToken)
    {
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        if (suspend)
        {
            organization.Suspend(context.Now);
        }
        else
        {
            organization.Reactivate();
        }

        context.Audit(id, suspend ? "organization.suspended" : "organization.reactivated", $"Organization {(suspend ? "suspended" : "reactivated")}: {organization.Name}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Hides the organisation (soft delete) and disables all its users. History and audit entries are kept.</summary>
public sealed class DeleteOrganizationHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        var users = await store.GetOrganizationUsersAsync(id, cancellationToken);
        foreach (var user in users.Where(u => u.Status != UserStatus.Disabled))
        {
            user.Disable(context.Now);
        }

        organization.Suspend(context.Now);
        store.Remove(organization);
        context.Audit(id, "organization.deleted", $"Organization deleted: {organization.Name} ({users.Count} users disabled)", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

public sealed class ChangeSubscriptionHandler(IAdminStore store, AdminContext context, IPlatformSettings settings)
{
    public async Task HandleAsync(Guid id, ChangeSubscriptionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        var modules = await OrganizationChecks.ModulesAsync(store, request.Modules, organization.Modules, cancellationToken);
        // Editing a running trial keeps its end date, even when the trial length setting changed since it started.
        var trialDays = request.Term == SubscriptionTerm.Trial && organization.Term == SubscriptionTerm.Trial && request.StartsOn == organization.StartsOn
            ? organization.EndsOn.DayNumber - organization.StartsOn.DayNumber
            : await OrganizationChecks.TrialDaysAsync(settings, cancellationToken);
        var terms = OrganizationChecks.Terms(request.Plan, request.Term, request.StartsOn, request.EndsOn, request.Amount, trialDays);

        organization.ChangeSubscription(terms, request.Status);
        organization.SetModules(modules);
        store.Add(SubscriptionEvent.Snapshot(organization, SubscriptionAction.Updated, context.Now));
        context.Audit(id, "subscription.updated", $"Subscription updated: {organization.Name} · {terms.Plan} · {terms.StartsOn:yyyy-MM-dd} → {terms.EndsOn:yyyy-MM-dd} · {request.Status}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

public sealed class RenewSubscriptionHandler(IAdminStore store, AdminContext context, IPlatformSettings settings)
{
    public async Task HandleAsync(Guid id, RenewSubscriptionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        var plan = request.KeepPackage ? organization.Plan : request.Plan!.Value;
        var trialDays = await OrganizationChecks.TrialDaysAsync(settings, cancellationToken);
        var terms = OrganizationChecks.Terms(plan, request.Term, request.StartsOn, request.EndsOn, request.Amount, trialDays);

        if (terms.EndsOn <= context.Today || terms.EndsOn <= organization.EndsOn)
        {
            throw new BusinessRuleException("invalid_renewal", "Invalid renewal", "A renewal must end after today and after the current end date.");
        }

        if (!request.KeepPackage)
        {
            organization.SetModules(await OrganizationChecks.ModulesAsync(store, request.Modules!, organization.Modules, cancellationToken));
        }

        organization.Renew(terms, context.Today);
        store.Add(SubscriptionEvent.Snapshot(organization, SubscriptionAction.Renewed, context.Now));
        context.Audit(id, "subscription.renewed", $"Subscription renewed: {organization.Name} · {terms.Plan} until {terms.EndsOn:yyyy-MM-dd}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Pause blocks new scans; the end date stays the same (SRS FR-ADM-SUB-06).</summary>
public sealed class SetSubscriptionPausedHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, bool pause, CancellationToken cancellationToken)
    {
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        var before = organization.SubscriptionStatus;
        if (pause)
        {
            organization.PauseSubscription();
        }
        else
        {
            organization.ResumeSubscription();
        }

        if (before == organization.SubscriptionStatus)
        {
            return;
        }

        store.Add(SubscriptionEvent.Snapshot(organization, pause ? SubscriptionAction.Paused : SubscriptionAction.Resumed, context.Now));
        context.Audit(id, pause ? "subscription.paused" : "subscription.resumed", $"Subscription {(pause ? "paused" : "resumed")}: {organization.Name}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

public sealed class SetScanningHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, bool enabled, CancellationToken cancellationToken)
    {
        var organization = await OrganizationChecks.LoadAsync(store, id, cancellationToken);
        organization.SetScanning(enabled);
        context.Audit(id, enabled ? "scanning.enabled" : "scanning.paused", $"Scanning {(enabled ? "enabled" : "paused")}: {organization.Name}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

public sealed class SetModuleScanModeHandler(IAdminStore store, AdminContext context)
{
    public async Task HandleAsync(Guid id, string moduleCode, SetScanModeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (organization, setting) = await ModuleScan.LoadAsync(store, id, moduleCode, cancellationToken);
        setting.SetMode(request.Mode);
        context.Audit(id, "scanning.mode-changed", $"Scan mode for {setting.ModuleCode} set to {request.Mode}: {organization.Name}", "organization", id);
        await store.SaveChangesAsync(cancellationToken);
    }
}

internal static class ModuleScan
{
    public static async Task<(Organization Organization, ModuleScanSetting Setting)> LoadAsync(
        IAdminStore store,
        Guid organizationId,
        string moduleCode,
        CancellationToken cancellationToken)
    {
        var organization = await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        var code = moduleCode.Trim().ToLowerInvariant();
        if (!organization.Modules.Contains(code))
        {
            throw new NotFoundException("module");
        }

        var setting = await store.FindScanSettingAsync(organizationId, code, cancellationToken);
        if (setting is null)
        {
            setting = ModuleScanSetting.For(organizationId, code);
            store.Add(setting);
        }

        return (organization, setting);
    }
}
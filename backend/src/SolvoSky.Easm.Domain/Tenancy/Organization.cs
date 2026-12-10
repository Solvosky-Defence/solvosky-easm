using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Tenancy;

/// <summary>Organisation status (SRS FR-ADM-ORG-05). Subscription status is separate (<see cref="SubscriptionStatus"/>).</summary>
public enum OrganizationStatus
{
    Active,

    /// <summary>Users cannot sign in, scans stop (SRS FR-AUTH-08).</summary>
    Suspended,
}

/// <summary>Subscription plans (SRS FR-ADM-SUB-01). Default allowances per plan: <see cref="PlanDefaults"/>.</summary>
public enum PlanTier
{
    Starter,
    Professional,
    Enterprise,
}

/// <summary>Subscription durations (SRS FR-ADM-SUB-05).</summary>
public enum SubscriptionTerm
{
    /// <summary>Free trial, amount must be 0.</summary>
    Trial,
    OneYear,
    ThreeYears,

    /// <summary>Start and end chosen freely.</summary>
    Custom,
}

/// <summary>Subscription statuses (SRS FR-ADM-SUB-06). Scanning is allowed only in Trial or Active.</summary>
public enum SubscriptionStatus
{
    Trial,
    Active,
    Paused,
    Expired,
    Cancelled,
}

/// <summary>Per-organisation limits (SRS FR-ADM-ORG-07). Defaults come from the plan; the Super Admin may override them.</summary>
public sealed record Allowances(int OrgAdmins, int Analysts, int Identifiers)
{
    public const int Max = 100_000;

    public bool IsValid => OrgAdmins is >= 1 and <= Max && Analysts is >= 0 and <= Max && Identifiers is >= 1 and <= Max;
}

/// <summary>
/// Built-in plan defaults (SRS FR-ADM-SUB-02). They apply until a Super Admin changes a plan in Platform settings →
/// Plans (FR-DYN-02).
/// </summary>
public static class PlanDefaults
{
    public static Allowances For(PlanTier plan) => plan switch
    {
        PlanTier.Starter => new Allowances(1, 4, 10),
        PlanTier.Professional => new Allowances(1, 24, 100),
        PlanTier.Enterprise => new Allowances(5, 95, 1000),
        _ => throw new ArgumentOutOfRangeException(nameof(plan)),
    };
}

/// <summary>One subscription period: plan, duration, dates and amount (SRS FR-ADM-SUB-03/05).</summary>
public sealed record SubscriptionTerms(PlanTier Plan, SubscriptionTerm Term, DateOnly StartsOn, DateOnly EndsOn, decimal Amount)
{
    /// <summary>Default trial length; the current one is the platform setting <c>subscription.trial-days</c>.</summary>
    public const int TrialDays = 15;

    /// <summary>Longest trial the platform setting allows.</summary>
    public const int MaxTrialDays = 90;

    public const decimal MaxAmount = 1_000_000_000m;

    /// <summary>End date calculated from the start date (all terms except Custom).</summary>
    public static DateOnly EndFor(DateOnly start, SubscriptionTerm term, int trialDays = TrialDays) => term switch
    {
        SubscriptionTerm.Trial => start.AddDays(trialDays),
        SubscriptionTerm.OneYear => start.AddYears(1),
        SubscriptionTerm.ThreeYears => start.AddYears(3),
        _ => throw new ArgumentOutOfRangeException(nameof(term), "Custom terms have a chosen end date."),
    };

    /// <summary>Null when valid, otherwise a user-facing reason.</summary>
    public string? Problem()
    {
        if (EndsOn <= StartsOn)
        {
            return "The end date must be after the start date.";
        }

        // The trial length is a platform setting, so an existing trial may be longer or shorter than today's value.
        var datesMatch = Term switch
        {
            SubscriptionTerm.Custom => true,
            SubscriptionTerm.Trial => EndsOn <= StartsOn.AddDays(MaxTrialDays),
            _ => EndsOn == EndFor(StartsOn, Term),
        };
        if (!datesMatch)
        {
            return "The dates do not match the selected duration.";
        }

        if (Amount < 0 || Amount > MaxAmount || decimal.Round(Amount, 2) != Amount)
        {
            return "Enter an amount of 0 or more with at most two decimals.";
        }

        return Term == SubscriptionTerm.Trial && Amount != 0 ? "A free trial has no amount." : null;
    }
}

/// <summary>
/// A customer organisation (tenant), created only by a Super Admin (SRS 4.2). Holds its current subscription
/// (plan, period, amount, status), enabled modules, allowances and the scanning switch. Every subscription change
/// is also written to the append-only <see cref="SubscriptionEvent"/> history.
/// Deleting hides the organisation (soft delete) and keeps its history for the audit trail.
/// </summary>
public sealed class Organization : Entity, ISoftDeletable
{
    public const int NameMaxLength = 150;
    public const int ReferenceMaxLength = 20;
    public const int ModuleCodeMaxLength = 50;
    public const int MaxModules = 50;

    private Organization()
    {
    }

    private Organization(string? reference, string name, DateOnly onboardedOn, Allowances allowances, SubscriptionTerms terms, IEnumerable<string> modules)
    {
        Reference = reference;
        Name = NormaliseName(name);
        Status = OrganizationStatus.Active;
        OnboardedOn = onboardedOn;
        ScanningEnabled = true;
        SetAllowancesUnchecked(allowances);
        ApplyTerms(terms);
        SubscriptionStatus = terms.Term == SubscriptionTerm.Trial ? SubscriptionStatus.Trial : SubscriptionStatus.Active;
        Modules = NormaliseModules(modules);
    }

    /// <summary>Human-friendly reference shown in the CPanel, e.g. ORG-2026-01.</summary>
    public string? Reference { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public OrganizationStatus Status { get; private set; }

    public DateTimeOffset? SuspendedAt { get; private set; }

    public DateOnly OnboardedOn { get; private set; }

    public int OrgAdminAllowance { get; private set; }

    public int AnalystAllowance { get; private set; }

    public int IdentifierAllowance { get; private set; }

    /// <summary>Organisation-level scanning switch (SRS FR-SCN-16). Off = no new scans, whatever the subscription.</summary>
    public bool ScanningEnabled { get; private set; }

    public PlanTier Plan { get; private set; }

    /// <summary>Codes of enabled catalogue modules (e.g. "brandguard"). Replaced as a whole on every change.</summary>
    public List<string> Modules { get; private set; } = [];

    public SubscriptionTerm Term { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public decimal Amount { get; private set; }

    public SubscriptionStatus SubscriptionStatus { get; private set; }

    /// <summary>Status to return to when a paused subscription is resumed.</summary>
    public SubscriptionStatus? StatusBeforePause { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsActive => Status == OrganizationStatus.Active;

    public Allowances Allowances => new(OrgAdminAllowance, AnalystAllowance, IdentifierAllowance);

    public SubscriptionTerms Terms => new(Plan, Term, StartsOn, EndsOn, Amount);

    /// <summary>Creates an organisation with its first subscription (SRS FR-ADM-ORG-03).</summary>
    public static Organization Create(string reference, string name, DateOnly onboardedOn, Allowances allowances, SubscriptionTerms terms, IEnumerable<string> modules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        ArgumentNullException.ThrowIfNull(allowances);
        ArgumentNullException.ThrowIfNull(terms);
        if (!allowances.IsValid)
        {
            throw new ArgumentException("Allowances are out of range.", nameof(allowances));
        }

        if (terms.Problem() is { } problem)
        {
            throw new ArgumentException(problem, nameof(terms));
        }

        return new Organization(reference.Trim(), name, onboardedOn, allowances, terms, modules);
    }

    /// <summary>Minimal organisation (Starter trial from today, UTC) – for tests and internal tooling.</summary>
    public static Organization Create(string name)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var terms = new SubscriptionTerms(PlanTier.Starter, SubscriptionTerm.Trial, today, SubscriptionTerms.EndFor(today, SubscriptionTerm.Trial), 0);
        return new Organization(null, name, today, PlanDefaults.For(PlanTier.Starter), terms, []);
    }

    /// <summary>Status shown in the CPanel: Suspended wins; Trial/Active become Expired after the end date.</summary>
    public string DisplayStatus(DateOnly today) =>
        Status == OrganizationStatus.Suspended ? "Suspended" : EffectiveSubscriptionStatus(today).ToString();

    public SubscriptionStatus EffectiveSubscriptionStatus(DateOnly today) =>
        SubscriptionStatus is SubscriptionStatus.Trial or SubscriptionStatus.Active && today > EndsOn
            ? SubscriptionStatus.Expired
            : SubscriptionStatus;

    /// <summary>Scans may start only for an active organisation with scanning on, in Trial/Active, within its period.</summary>
    public bool CanScan(DateOnly today) =>
        !IsDeleted
        && Status == OrganizationStatus.Active
        && ScanningEnabled
        && EffectiveSubscriptionStatus(today) is SubscriptionStatus.Trial or SubscriptionStatus.Active
        && today >= StartsOn;

    public void Rename(string name) => Name = NormaliseName(name);

    public void SetOnboardedOn(DateOnly date, DateOnly today)
    {
        if (date > today)
        {
            throw new ArgumentException("The onboarded date cannot be in the future.", nameof(date));
        }

        OnboardedOn = date;
    }

    /// <summary>True when the set of modules changed.</summary>
    public bool SetModules(IEnumerable<string> modules)
    {
        var next = NormaliseModules(modules);
        if (next.SequenceEqual(Modules, StringComparer.Ordinal))
        {
            return false;
        }

        Modules = next;
        return true;
    }

    /// <summary>
    /// Changes the allowances. An allowance can never be set below current usage (SRS FR-ADM-ORG-07).
    /// Returns false when nothing changed.
    /// </summary>
    public bool SetAllowances(Allowances allowances, int orgAdminsUsed, int analystsUsed, int identifiersUsed)
    {
        ArgumentNullException.ThrowIfNull(allowances);
        if (!allowances.IsValid)
        {
            throw new ArgumentException("Allowances are out of range.", nameof(allowances));
        }

        if (allowances.OrgAdmins < orgAdminsUsed || allowances.Analysts < analystsUsed || allowances.Identifiers < identifiersUsed)
        {
            throw new InvalidOperationException("An allowance cannot be lower than current usage.");
        }

        if (allowances == Allowances)
        {
            return false;
        }

        SetAllowancesUnchecked(allowances);
        return true;
    }

    /// <summary>Changes plan, period or amount, and optionally the status (Manage subscription).</summary>
    public void ChangeSubscription(SubscriptionTerms terms, SubscriptionStatus status)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (terms.Problem() is { } problem)
        {
            throw new ArgumentException(problem, nameof(terms));
        }

        ApplyTerms(terms);
        SubscriptionStatus = status;
        StatusBeforePause = null;
    }

    /// <summary>
    /// Renewal (SRS FR-ADM-SUB-08): the new end date must be later than today and than the current end date.
    /// Users and identifiers are kept. Status becomes Trial or Active.
    /// </summary>
    public void Renew(SubscriptionTerms terms, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (terms.Problem() is { } problem)
        {
            throw new ArgumentException(problem, nameof(terms));
        }

        if (terms.EndsOn <= today || terms.EndsOn <= EndsOn)
        {
            throw new InvalidOperationException("A renewal must end after today and after the current end date.");
        }

        // A renewal that continues the current period (starts by the day after it ends) extends it: the organisation
        // keeps its earlier start date, so scanning is not interrupted until the new term begins.
        var continues = terms.StartsOn <= EndsOn.AddDays(1) && StartsOn < terms.StartsOn;
        var start = continues ? StartsOn : terms.StartsOn;

        ApplyTerms(terms with { StartsOn = start });
        SubscriptionStatus = terms.Term == SubscriptionTerm.Trial ? SubscriptionStatus.Trial : SubscriptionStatus.Active;
        StatusBeforePause = null;
    }

    public void PauseSubscription()
    {
        if (SubscriptionStatus == SubscriptionStatus.Paused)
        {
            return;
        }

        StatusBeforePause = SubscriptionStatus;
        SubscriptionStatus = SubscriptionStatus.Paused;
    }

    public void ResumeSubscription()
    {
        if (SubscriptionStatus != SubscriptionStatus.Paused)
        {
            return;
        }

        SubscriptionStatus = StatusBeforePause ?? SubscriptionStatus.Active;
        StatusBeforePause = null;
    }

    public void SetScanning(bool enabled) => ScanningEnabled = enabled;

    public void Suspend(DateTimeOffset now)
    {
        Status = OrganizationStatus.Suspended;
        SuspendedAt = now;
    }

    public void Reactivate()
    {
        Status = OrganizationStatus.Active;
        SuspendedAt = null;
    }

    private void ApplyTerms(SubscriptionTerms terms)
    {
        Plan = terms.Plan;
        Term = terms.Term;
        StartsOn = terms.StartsOn;
        EndsOn = terms.EndsOn;
        Amount = terms.Amount;
    }

    private void SetAllowancesUnchecked(Allowances allowances)
    {
        OrgAdminAllowance = allowances.OrgAdmins;
        AnalystAllowance = allowances.Analysts;
        IdentifierAllowance = allowances.Identifiers;
    }

    private static List<string> NormaliseModules(IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var list = modules
            .Select(m => m?.Trim().ToLowerInvariant() ?? string.Empty)
            .Where(m => m.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        if (list.Count > MaxModules || list.Any(m => m.Length > ModuleCodeMaxLength))
        {
            throw new ArgumentException("Too many or invalid module codes.", nameof(modules));
        }

        return list;
    }

    private static string NormaliseName(string name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > NameMaxLength || value.Any(char.IsControl))
        {
            throw new ArgumentException($"Organisation name must be 1–{NameMaxLength} characters without control characters.", nameof(name));
        }

        return value;
    }
}

public enum SubscriptionAction
{
    Created,
    Updated,
    Renewed,
    Paused,
    Resumed,
    ModulesChanged,
    AllowancesChanged,
}

/// <summary>Append-only subscription history entry (SRS FR-ADM-SUB-09): a snapshot after each change.</summary>
public sealed class SubscriptionEvent : Entity, ITenantOwned
{
    private SubscriptionEvent()
    {
    }

    public Guid OrganizationId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public SubscriptionAction Action { get; private set; }

    public PlanTier Plan { get; private set; }

    public List<string> Modules { get; private set; } = [];

    public SubscriptionTerm Term { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public decimal Amount { get; private set; }

    public SubscriptionStatus Status { get; private set; }

    public int OrgAdminAllowance { get; private set; }

    public int AnalystAllowance { get; private set; }

    public int IdentifierAllowance { get; private set; }

    public static SubscriptionEvent Snapshot(Organization organization, SubscriptionAction action, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(organization);
        return new SubscriptionEvent
        {
            OrganizationId = organization.Id,
            OccurredAt = now,
            Action = action,
            Plan = organization.Plan,
            Modules = [.. organization.Modules],
            Term = organization.Term,
            StartsOn = organization.StartsOn,
            EndsOn = organization.EndsOn,
            Amount = organization.Amount,
            Status = organization.SubscriptionStatus,
            OrgAdminAllowance = organization.OrgAdminAllowance,
            AnalystAllowance = organization.AnalystAllowance,
            IdentifierAllowance = organization.IdentifierAllowance,
        };
    }
}
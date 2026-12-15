using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Admin;

// Super Admin Panel (CPanel, SRS 4): ports, DTOs and list queries.
// Writes go through one handler per use case; reads are SQL projections served by IAdminQueries
// (Infrastructure) – both work across all organisations, so they are only reachable through the Super Admin policy.

// ── Ports (implemented in Infrastructure) ─────────────────────────────────────────────────────────────

public enum ReferenceKind
{
    Organization,
    User,
    Takedown,
}

/// <summary>Usage counted against an organisation's allowances.</summary>
public sealed record OrganizationUsage(int OrgAdmins, int Analysts, int Identifiers);

public sealed record IdentifierTypeRule(string Code, string Name, string ValidationRule);

/// <summary>Write-side access for CPanel use cases. Bypasses the tenant filter on purpose (platform administration).</summary>
public interface IAdminStore
{
    Task<Organization?> FindOrganizationAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> OrganizationNameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken);

    /// <summary>Next human-friendly reference from a database sequence, e.g. ORG-2026-07.</summary>
    Task<string> NextReferenceAsync(ReferenceKind kind, int year, CancellationToken cancellationToken);

    Task<OrganizationUsage> GetUsageAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Serialises seat changes of one organisation (invite, reactivate, role change): its row stays locked until the
    /// returned scope is committed or disposed, so two requests at the same moment cannot both take the last seat
    /// (security audit 2026-12-14, X-2c7c4f6a25). Read the usage after this call.
    /// </summary>
    Task<ISeatChangeScope> BeginSeatChangeAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Accounts created in the organisation since <paramref name="since"/>, suspended ones included.</summary>
    Task<int> CountUsersCreatedSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<User?> FindUserAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalisedEmail, Guid? exceptUserId, CancellationToken cancellationToken);

    Task<IReadOnlyList<User>> GetOrganizationUsersAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Identifier?> FindIdentifierAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Keys "typeCode|value" of the organisation's current (not removed) identifiers.</summary>
    Task<IReadOnlySet<string>> GetIdentifierKeysAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Keys ("type|value") among <paramref name="values"/> that another, not deleted organisation already has (not
    /// removed, not rejected). Used to hold such identifiers for a manual ownership review instead of verifying them automatically.
    /// </summary>
    Task<IReadOnlySet<string>> GetIdentifierKeysOfOtherOrganizationsAsync(Guid organizationId, IReadOnlyCollection<string> values, CancellationToken cancellationToken);

    Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken);

    /// <summary>Codes of catalogue modules that may be subscribed to (not hidden).</summary>
    Task<IReadOnlySet<string>> GetModuleCodesAsync(CancellationToken cancellationToken);

    Task<ModuleScanSetting?> FindScanSettingAsync(Guid organizationId, string moduleCode, CancellationToken cancellationToken);

    Task<Takedown?> FindTakedownAsync(Guid id, CancellationToken cancellationToken);

    void Add(Organization organization);

    void Add(SubscriptionEvent subscriptionEvent);

    void Add(User user);

    void Add(Identifier identifier);

    void Add(ModuleScanSetting setting);

    void Add(Takedown takedown);

    void Add(AuditEntry entry);

    void Remove(Organization organization);

    void Remove(Identifier identifier);

    /// <summary>
    /// Removes the identifier AND every result found for it (assets, findings, their history, change history, WHOIS
    /// records) in one transaction. <paramref name="beforeSave"/> gets the number of findings deleted (for the audit
    /// entry, saved in the same transaction).
    /// </summary>
    Task<int> RemoveWithResultsAsync(Identifier identifier, Action<int> beforeSave, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the organisation AND every scan result of it (assets, findings, their history, change history, WHOIS
    /// records) in one transaction, together with the other tracked changes (disabled users).
    /// <paramref name="beforeSave"/> gets the number of findings deleted (for the audit entry).
    /// </summary>
    Task<int> RemoveWithResultsAsync(Organization organization, Action<int> beforeSave, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Read side of the CPanel: paged lists and details projected in SQL.</summary>
public interface IAdminQueries
{
    Task<AdminOverviewDto> GetOverviewAsync(DateOnly today, CancellationToken cancellationToken);

    Task<PagedResult<OrganizationListItemDto>> ListOrganizationsAsync(OrganizationListQuery query, DateOnly today, CancellationToken cancellationToken);

    Task<OrganizationDetailDto?> GetOrganizationAsync(Guid id, DateOnly today, CancellationToken cancellationToken);

    /// <summary>
    /// Subscription history, newest first, with "what changed" and "changed by". <paramref name="from"/> and
    /// <paramref name="to"/> limit the entries returned; the changes are always worked out from the full history.
    /// </summary>
    Task<IReadOnlyList<SubscriptionEventDto>> GetSubscriptionHistoryAsync(
        Guid organizationId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ModuleSettingDto>> GetModuleSettingsAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<PagedResult<AdminUserDto>> ListUsersAsync(UserListQuery query, CancellationToken cancellationToken);

    Task<PagedResult<IdentifierDto>> ListIdentifiersAsync(IdentifierListQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken);

    Task<PagedResult<TakedownDto>> ListTakedownsAsync(TakedownListQuery query, CancellationToken cancellationToken);

    Task<PagedResult<ActivityDto>> ListActivityAsync(ActivityListQuery query, CancellationToken cancellationToken);

    /// <summary>The same filters and sort as <see cref="ListActivityAsync"/>, at most <paramref name="max"/> rows (exports).</summary>
    Task<IReadOnlyList<ActivityDto>> ExportActivityAsync(ActivityListQuery query, int max, CancellationToken cancellationToken);
}

// ── DTOs ──────────────────────────────────────────────────────────────────────────────────────────────

public sealed record AllowancesDto(int OrgAdmins, int Analysts, int Identifiers);

public sealed record UsageDto(int OrgAdmins, int Analysts, int Identifiers);

public sealed record OrganizationListItemDto(
    Guid Id,
    string? Reference,
    string Name,
    string? RootDomain,
    PlanTier Plan,
    int ModuleCount,
    decimal Amount,
    DateOnly OnboardedOn,
    DateOnly StartsOn,
    DateOnly EndsOn,
    int DaysRemaining,
    UsageDto Usage,
    AllowancesDto Allowances,
    OrganizationStatus OrganizationStatus,
    SubscriptionStatus SubscriptionStatus,
    string Status); // What the CPanel shows: Suspended, or the effective subscription status (Expired after the end date).

public sealed record OrganizationDetailDto(
    Guid Id,
    string? Reference,
    string Name,
    string? RootDomain,
    DateOnly OnboardedOn,
    PlanTier Plan,
    IReadOnlyList<string> Modules,
    SubscriptionTerm Term,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal Amount,
    int DaysRemaining,
    OrganizationStatus OrganizationStatus,
    SubscriptionStatus SubscriptionStatus,
    string Status,
    bool ScanningEnabled,
    bool CanScan,
    AllowancesDto Allowances,
    UsageDto Usage,
    DateTimeOffset CreatedAt);

public sealed record SubscriptionEventDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    SubscriptionAction Action,
    PlanTier Plan,
    IReadOnlyList<string> Modules,
    SubscriptionTerm Term,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal Amount,
    SubscriptionStatus Status,
    AllowancesDto Allowances,
    string? ChangedBy,
    IReadOnlyList<string> Changes);

public sealed record ModuleSettingDto(string ModuleCode, ScanMode Mode, DateTimeOffset? LastRequestedAt);

public sealed record AdminUserDto(
    Guid Id,
    string? Reference,
    string Name,
    string Email,
    UserRole Role,
    UserStatus Status,
    Guid? OrganizationId,
    string? OrganizationName,
    DateTimeOffset? InvitationSentAt,
    DateTimeOffset? InvitationExpiresAt,
    int InvitationCount,
    DateTimeOffset? LastSignInAt,
    bool MfaEnabled,
    DateTimeOffset CreatedAt,
    EmailStatus? InvitationEmailStatus = null,
    string? InvitationEmailError = null);

public sealed record IdentifierDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string TypeCode,
    string TypeName,
    string Value,
    VerificationStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote,
    DateTimeOffset? LastScannedAt);

public sealed record TakedownDto(
    Guid Id,
    string Reference,
    Guid OrganizationId,
    string OrganizationName,
    string? RootDomain,
    string Title,
    string Vector,
    string TargetUrl,
    TakedownPriority Priority,
    TakedownStatus Status,
    DateOnly FiledOn,
    DateOnly DueOn,
    string? LatestNote,
    DateTimeOffset? ResolvedAt);

public sealed record ActivityDto(Guid Id, DateTimeOffset OccurredAt, Guid? OrganizationId, string? OrganizationName, string Action, string Summary, Guid? ActorUserId, string? ActorName);

public sealed record AdminOverviewDto(
    int Organizations,
    int ActiveOrganizations,
    int TrialOrganizations,
    int ExpiringWithin30Days,
    int Users,
    int Identifiers,
    int PendingIdentifiers,
    int OpenTakedowns,
    IReadOnlyList<ActivityDto> RecentActivity);

/// <summary>Returned once when a user is invited or re-invited. The temporary password is never stored readable.</summary>
/// <summary>
/// Result of an invitation. <see cref="EmailQueued"/> = true: the temporary password is e-mailed only and both
/// password fields are null. False (e-mail off): the password is returned once for the Super Admin to hand over.
/// </summary>
public sealed record InvitationResult(Guid UserId, string? Reference, string Email, string? TemporaryPassword, DateTimeOffset? ExpiresAt, bool EmailQueued);

// ── List queries (bound from the query string) ───────────────────────────────────────────────────────

public sealed class OrganizationListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["name", "reference", "plan", "amount", "endsOn", "onboardedOn", "createdAt"];

    public PlanTier? Plan { get; init; }

    /// <summary>Display status: Active, Trial, Paused, Expired, Cancelled or Suspended.</summary>
    public string? Status { get; init; }

    /// <summary>Only subscriptions ending within this many days (or already expired when 0).</summary>
    public int? ExpiresWithinDays { get; init; }
}

public sealed class OrganizationListQueryValidator : PagedQueryValidator<OrganizationListQuery>
{
    public static readonly string[] Statuses = ["Active", "Trial", "Paused", "Expired", "Cancelled", "Suspended"];

    public OrganizationListQueryValidator()
    {
        RuleFor(x => x.Plan).IsInEnum();
        RuleFor(x => x.Status).Must(s => s is null || Statuses.Contains(s)).WithMessage($"Status must be one of: {string.Join(", ", Statuses)}.");
        RuleFor(x => x.ExpiresWithinDays).InclusiveBetween(0, 3650);
    }
}

public sealed class UserListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["name", "email", "reference", "role", "status", "createdAt", "lastSignInAt"];

    public Guid? OrganizationId { get; init; }

    public UserRole? Role { get; init; }

    public UserStatus? Status { get; init; }
}

public sealed class UserListQueryValidator : PagedQueryValidator<UserListQuery>
{
    public UserListQueryValidator()
    {
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class IdentifierListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["value", "type", "status", "submittedAt", "lastScannedAt"];

    public Guid? OrganizationId { get; init; }

    public string? Type { get; init; }

    public VerificationStatus? Status { get; init; }
}

public sealed class IdentifierListQueryValidator : PagedQueryValidator<IdentifierListQuery>
{
    public IdentifierListQueryValidator()
    {
        RuleFor(x => x.Type).SafeText(50);
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class TakedownListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["reference", "priority", "status", "filedOn", "dueOn"];

    public Guid? OrganizationId { get; init; }

    public TakedownPriority? Priority { get; init; }

    public TakedownStatus? Status { get; init; }
}

public sealed class TakedownListQueryValidator : PagedQueryValidator<TakedownListQuery>
{
    public TakedownListQueryValidator()
    {
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class ActivityListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["occurredAt"];

    public Guid? OrganizationId { get; init; }

    /// <summary>Only platform-level events (no organisation).</summary>
    public bool? PlatformOnly { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }
}

public sealed class ActivityListQueryValidator : PagedQueryValidator<ActivityListQuery>
{
    public ActivityListQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null);
    }
}

/// <summary>An open seat change (see <see cref="IAdminStore.BeginSeatChangeAsync"/>). Disposing without commit rolls back.</summary>
public interface ISeatChangeScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
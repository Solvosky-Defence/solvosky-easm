using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Workspace;

// ── Ports ──────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>Effective permissions of a role, read from <c>catalog.role_permissions</c> (cached reference data).</summary>
public interface IPermissionReader
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(UserRole role, CancellationToken cancellationToken);
}

/// <summary>
/// Read side of the organisation workspace. Tenant-owned data is read THROUGH the global tenant filter (the
/// organisation comes from the token), never with <c>IgnoreQueryFilters()</c> – that is reserved for the CPanel.
/// </summary>
public interface IWorkspaceQueries
{
    Task<MeUserRow?> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<MeOrganizationDto?> GetOrganizationAsync(Guid organizationId, DateOnly today, CancellationToken cancellationToken);

    /// <summary>Module codes enabled for the organisation (its subscription), or null if it does not exist.</summary>
    Task<IReadOnlyList<string>?> GetEnabledModulesAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<PagedResult<WatchListItemDto>> ListWatchListAsync(WatchListQuery query, CancellationToken cancellationToken);

    Task<WatchListItemDto?> GetWatchListItemAsync(Guid id, CancellationToken cancellationToken);
}

// ── DTOs ───────────────────────────────────────────────────────────────────────────────────────────────

public sealed record MeUserRow(Guid Id, string? Reference, string DisplayName, string Email, UserRole Role, Guid? OrganizationId);

public sealed record MeUserDto(Guid Id, string? Reference, string DisplayName, string Email, UserRole Role);

public sealed record MeOrganizationDto(
    Guid Id,
    string? Reference,
    string Name,
    string? RootDomain,
    PlanTier Plan,
    SubscriptionStatus SubscriptionStatus,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool ScanningEnabled);

/// <summary>
/// Who is signed in and what they may use (SRS FR-ROLE-07): the UI adapts to it, the API enforces it again on
/// every request. Contains no secrets (no hashes, stamps, MFA data or session IDs).
/// </summary>
public sealed record MeResponse(
    MeUserDto User,
    MeOrganizationDto? Organization,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Permissions);

/// <param name="Subdomains">Live subdomains found under a domain or subdomain identifier (null for other types).</param>
/// <param name="Addresses">Public IP addresses found (1 for an IP address identifier; null for other types).</param>
/// <param name="OpenAlerts">Open alerts on assets found under the identifier, by severity.</param>
public sealed record WatchListItemDto(
    Guid Id,
    string Type,
    string TypeName,
    string Value,
    VerificationStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset? LastScannedAt = null,
    int? Subdomains = null,
    int? Addresses = null,
    WatchList.WatchListAlertCounts? OpenAlerts = null);

// ── Queries ────────────────────────────────────────────────────────────────────────────────────────────

public sealed class WatchListQuery : PagedQuery
{
    public static readonly string[] SortFields = ["value", "type", "status", "submittedAt"];

    public string? Type { get; init; }

    /// <summary>Watch List tab (see <see cref="WatchList.WatchListGroups"/>), e.g. <c>app-urls</c>.</summary>
    public string? Group { get; init; }

    public VerificationStatus? Status { get; init; }
}

public sealed class WatchListQueryValidator : PagedQueryValidator<WatchListQuery>
{
    public WatchListQueryValidator()
    {
        RuleFor(x => x.Type).SafeText(50);
        RuleFor(x => x.Group).Must(g => g is null || WatchList.WatchListGroups.IsKnown(g)).WithMessage("Unknown Asset Radar tab.");
        RuleFor(x => x.Status).IsInEnum();
    }
}
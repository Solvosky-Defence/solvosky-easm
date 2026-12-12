using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>What expires: a website's TLS certificate or a registered domain.</summary>
public enum ExpiryKind
{
    Certificate,
    Domain,
}

/// <summary>How urgent a renewal is: Expired / Critical (≤ 7 days) red, Warning (≤ 30 days) amber, Healthy green.</summary>
public enum ExpiryUrgency
{
    Expired,
    Critical,
    Warning,
    Healthy,
}

/// <summary>One certificate or domain that expires soon (or has expired).</summary>
public sealed record ExpiringItemDto(ExpiryKind Kind, string Name, DateOnly ExpiresOn, int DaysLeft, ExpiryUrgency Urgency, string ModuleCode, string SubModuleCode);

/// <summary>A change in the attack surface: a finding found or fixed.</summary>
public sealed record SurfaceChangeDto(
    Guid FindingId,
    string Reference,
    string Title,
    FindingSeverity Severity,
    bool Fixed,
    DateTimeOffset At,
    string ModuleCode,
    string SubModuleCode,
    string SubModuleName,
    string Asset);

/// <summary>A host with open findings; <see cref="WorstModuleCode"/>/<see cref="WorstSubModuleCode"/> hold its most serious one (for the link).</summary>
public sealed record ExposedAssetDto(string Asset, SeverityCountsDto Open, string WorstModuleCode, string WorstSubModuleCode);

/// <summary>How long a finding has been open.</summary>
public sealed record AgeBandDto(string Label, int Count);

/// <summary>An old Critical or High finding still open.</summary>
public sealed record OldFindingDto(Guid FindingId, string Reference, string Title, FindingSeverity Severity, int DaysOpen, string ModuleCode, string SubModuleCode);

/// <summary>One day of the last week: findings found that day by severity, and how many were fixed.</summary>
public sealed record ChangeDayDto(DateOnly Day, SeverityCountsDto Found, int Fixed);

/// <summary>The lower half of the overview page.</summary>
public sealed record InsightsDto(
    IReadOnlyList<ExpiringItemDto> Expiring,
    IReadOnlyList<ChangeDayDto> ChangeDays,
    IReadOnlyList<SurfaceChangeDto> Changes,
    IReadOnlyList<ExposedAssetDto> ExposedAssets,
    IReadOnlyList<AgeBandDto> Age,
    IReadOnlyList<OldFindingDto> Oldest);

// ── Raw rows read by IDashboardQueries.InsightsDataAsync (current organisation only) ──

public sealed record ExpiryRow(ExpiryKind Kind, string Name, DateTimeOffset ExpiresAt);

public sealed record ChangeRow(Guid FindingId, string Reference, string Title, FindingSeverity Severity, bool Fixed, DateTimeOffset At, string ModuleCode, string SubModuleCode, string Asset);

public sealed record OpenFindingRow(Guid FindingId, string Reference, string Title, FindingSeverity Severity, DateTimeOffset FirstSeenAt, string ModuleCode, string SubModuleCode, string Asset);

/// <summary>A finding found (or fixed) at a time – for the per-day counts, without its details.</summary>
public sealed record ChangeMoment(string ModuleCode, FindingSeverity Severity, bool Fixed, DateTimeOffset At);

public sealed record InsightsData(
    IReadOnlyList<ExpiryRow> Expiries,
    IReadOnlyList<ChangeRow> Changes,
    IReadOnlyList<OpenFindingRow> Open,
    IReadOnlyList<ChangeMoment> Moments);
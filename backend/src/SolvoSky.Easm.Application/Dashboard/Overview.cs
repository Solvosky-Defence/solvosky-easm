using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>One module on the overview: its rating (after its first scan), open findings and last scan.</summary>
/// <param name="FirstPage">Route key of its first page, for the link (null when it has none).</param>
public sealed record ModulePostureDto(
    string Code,
    string Name,
    string? Description,
    string IconKey,
    string RouteKey,
    string Status,
    string? FirstPage,
    PostureRating? Rating,
    SeverityCountsDto Open,
    DateTimeOffset? LastScanAt);

/// <summary>
/// One day (UTC): findings found and fixed that day, and the findings still open at its end by severity.
/// </summary>
public sealed record TrendPointDto(DateOnly Day, int Opened, int Resolved, SeverityCountsDto Open);

/// <summary>One of the most serious open findings.</summary>
public sealed record TopRiskDto(
    Guid Id,
    string Reference,
    string Title,
    FindingSeverity Severity,
    string ModuleCode,
    string SubModuleCode,
    DateTimeOffset FirstSeenAt);

/// <summary>
/// The organisation's overview page: overall rating (null before the first finished scan), open findings by severity,
/// activity of the last <see cref="OverviewBuilder.TrendDays"/> days, the most serious findings and each module.
/// </summary>
public sealed record OverviewDto(
    PostureRating? Rating,
    SeverityCountsDto Open,
    int Assets,
    int NewLast7Days,
    int ResolvedLast30Days,
    DateTimeOffset? LastScanAt,
    IReadOnlyList<ModulePostureDto> Modules,
    IReadOnlyList<TrendPointDto> Trend,
    IReadOnlyList<TopRiskDto> TopRisks);

/// <summary>Open findings of one module and severity.</summary>
public sealed record OpenCountRow(string ModuleCode, FindingSeverity Severity, int Count);

/// <summary>When a module's last scan finished (succeeded or partly).</summary>
public sealed record ModuleScanRow(string ModuleCode, DateTimeOffset FinishedAt);

/// <summary>
/// When a finding was found and when it stopped being open (null while open). <paramref name="Fixed"/>: it was
/// fixed (by the scanner or a person) – not accepted as a risk or marked a false positive.
/// </summary>
public sealed record FindingLife(string ModuleCode, FindingSeverity Severity, DateTimeOffset FoundAt, DateTimeOffset? ClosedAt, bool Fixed);

/// <summary>The current organisation's raw numbers, read by <see cref="IDashboardQueries.OverviewDataAsync"/>.</summary>
public sealed record OverviewData(
    IReadOnlyList<OpenCountRow> Open,
    IReadOnlyList<ModuleScanRow> LastScans,
    int Assets,
    IReadOnlyList<FindingLife> Lives,
    IReadOnlyList<TopRiskDto> TopRisks);
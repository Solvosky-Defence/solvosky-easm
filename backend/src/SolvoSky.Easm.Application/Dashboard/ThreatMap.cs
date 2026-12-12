using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>
/// One place on the Global Threat Map: the organisation's live assets whose public IP addresses are located there
/// (same city or a few kilometres apart), with their open findings.
/// </summary>
public sealed record ThreatMapPointDto(
    double Latitude,
    double Longitude,
    string? City,
    string? Region,
    string? Country,
    string? CountryCode,
    int Assets,
    int Addresses,
    int OpenFindings,
    FindingSeverity? MaxSeverity,
    IReadOnlyList<string> Hosts,
    IReadOnlyList<string> Ips,
    IReadOnlyList<string> Networks);

/// <summary>Map data of the current organisation. <see cref="PendingAddresses"/> are not located yet.</summary>
public sealed record ThreatMapDto(
    IReadOnlyList<ThreatMapPointDto> Points,
    int LocatedAddresses,
    int PendingAddresses,
    int Countries,
    DateTimeOffset? UpdatedAt);

public interface IDashboardQueries
{
    /// <summary>Map points of the current organisation (tenant filter), at most <paramref name="maxPoints"/>.</summary>
    Task<ThreatMapDto> ThreatMapAsync(int maxPoints, CancellationToken cancellationToken);

    /// <summary>
    /// Overview numbers of the current organisation (tenant filter): open findings per module and severity, last finished
    /// scan per module, live assets, findings found and fixed since <paramref name="since"/>, and the most serious open findings.
    /// </summary>
    Task<OverviewData> OverviewDataAsync(DateTimeOffset since, int maxTopRisks, CancellationToken cancellationToken);

    /// <summary>
    /// Insights rows of the current organisation (tenant filter): certificates and domains expiring between
    /// <paramref name="expiredAfter"/> and <paramref name="expiringBefore"/>, findings found or fixed since
    /// <paramref name="changedSince"/>, and every open finding with its host.
    /// </summary>
    Task<InsightsData> InsightsDataAsync(DateTimeOffset expiringBefore, DateTimeOffset expiredAfter, DateTimeOffset changedSince, CancellationToken cancellationToken);
}

public sealed class GetThreatMapHandler(WorkspaceContext context, IDashboardQueries queries)
{
    public const int MaxPoints = 500;

    public Task<ThreatMapDto> HandleAsync(CancellationToken cancellationToken)
    {
        _ = context.RequireOrganizationId();
        return queries.ThreatMapAsync(MaxPoints, cancellationToken);
    }
}
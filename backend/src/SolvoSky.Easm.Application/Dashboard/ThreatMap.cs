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

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>
/// Read side of the customer Watch List: what the scans found under each identifier. Everything is read THROUGH
/// the tenant filter (the organisation in the token). Read-only – organisation users never add or remove assets.
/// </summary>
public interface IWatchListQueries
{
    /// <summary>The identifier, or null when it does not exist in the current organisation (shown as 404).</summary>
    Task<WatchListTarget?> GetTargetAsync(Guid id, CancellationToken cancellationToken);

    Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Every identifier of the organisation (type, value, status) – at most <paramref name="max"/>.</summary>
    Task<IReadOnlyList<WatchListTarget>> ListTargetsAsync(int max, CancellationToken cancellationToken);

    /// <summary>Hosts (domain and subdomain assets) whose registered root is one of <paramref name="roots"/>.</summary>
    Task<IReadOnlyList<WatchListHostRow>> ListHostsAsync(IReadOnlyCollection<string> roots, bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Hosts of the organisation that point at <paramref name="ip"/> (IP address identifiers).</summary>
    Task<IReadOnlyList<WatchListHostRow>> ListHostsOnAddressAsync(string ip, int max, CancellationToken cancellationToken);

    Task<PagedResult<WatchListSubdomainDto>> ListSubdomainsAsync(string root, WatchListSubdomainQuery query, CancellationToken cancellationToken);

    /// <summary>Where the addresses are (shared IP location cache), by canonical address text.</summary>
    Task<IReadOnlyDictionary<string, WatchListLocation>> GetLocationsAsync(IReadOnlyCollection<string> ips, CancellationToken cancellationToken);

    /// <summary>Open alerts on assets found under the given identifiers (at most a safe upper bound of rows).</summary>
    Task<IReadOnlyList<WatchListAlertRow>> ListOpenAlertsAsync(IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken);

    /// <summary>Alerts under the given identifiers that were closed (fixed, accepted, false positive or auto-resolved) at or after <paramref name="since"/>.</summary>
    Task<IReadOnlyList<WatchListAlertRow>> ListClosedAlertsAsync(IReadOnlyList<WatchListTarget> targets, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Identifiers with the list's filters (type, status, search), at most <paramref name="max"/>.</summary>
    Task<IReadOnlyList<WatchListItemDto>> ExportIdentifiersAsync(WatchListExportQuery query, int max, CancellationToken cancellationToken);
}

// ── Rows and DTOs ──────────────────────────────────────────────────────────────────────────────────────

public sealed record WatchListTarget(
    Guid Id,
    string Type,
    string Value,
    VerificationStatus Status,
    DateTimeOffset? LastScannedAt = null,
    DateTimeOffset? AddedAt = null,
    DateTimeOffset? VerifiedAt = null);

/// <summary>A domain or subdomain asset as the Watch List needs it (addresses as stored, not yet filtered).</summary>
public sealed record WatchListHostRow(
    string RootDomain,
    AssetKind Kind,
    string Name,
    AssetState State,
    IReadOnlyList<string> Addresses,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);

public sealed record WatchListLocation(string? Asn, string? Network, string? Country, string? City);

public sealed record WatchListSummaryDto(
    int Identifiers,
    int Verified,
    int Pending,
    int Rejected,
    int Subdomains,
    int NewSubdomains,
    int InactiveSubdomains,
    int Addresses,
    IReadOnlyDictionary<string, int> Groups)
{
    /// <summary>Rows on the "Subdomains" tab: every subdomain found, plus subdomain identifiers not found yet.</summary>
    public int SubdomainsListed { get; init; }

    /// <summary>Latest scan of any identifier.</summary>
    public DateTimeOffset? LastScanAt { get; init; }

    /// <summary>Open alerts on the watched assets, by severity.</summary>
    public WatchListAlertCounts OpenAlerts { get; init; } = WatchListAlertCounts.None;

    /// <summary>Subdomains discovered per day, last 30 India days.</summary>
    public IReadOnlyList<WatchListTrendPoint> Discovery { get; init; } = [];

    /// <summary>Networks hosting the most public addresses.</summary>
    public IReadOnlyList<WatchListCount> Networks { get; init; } = [];

    /// <summary>Countries with the most public addresses.</summary>
    public IReadOnlyList<WatchListCount> Countries { get; init; } = [];
}

public sealed record WatchListSubdomainDto(
    Guid Id,
    string Name,
    AssetState State,
    IReadOnlyList<string> Addresses,
    bool Wildcard,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);

public sealed record WatchListAddressDto(
    string Ip,
    string Version,
    int HostCount,
    IReadOnlyList<string> Hosts,
    string? Asn,
    string? Network,
    string? Country,
    string? City,
    DateTimeOffset? LastSeenAt);
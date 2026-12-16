using System.Text.RegularExpressions;

using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.WatchList.Profile;

/// <summary>
/// Read side of one Watch List asset's detail page (overview, DNS, web security, alerts, history). Everything goes
/// through the tenant filter; the target always comes from the organisation's own identifier.
/// </summary>
public interface IWatchListProfileQueries
{
    /// <summary>What the scans saw on the identifier's own host name (probe, TLS), or null when not seen yet.</summary>
    Task<WatchListHostDto?> GetHostAsync(string name, CancellationToken cancellationToken);

    Task<WatchListWhoisDto?> GetWhoisAsync(string domain, CancellationToken cancellationToken);

    /// <summary>The DNS records collected for the host name by the last scan, or null when never collected.</summary>
    Task<WatchListDnsRecordsDto?> GetDnsRecordsAsync(string name, CancellationToken cancellationToken);

    /// <summary>Live hosts under the root that answered on HTTP or HTTPS.</summary>
    Task<int> CountWebHostsAsync(string root, CancellationToken cancellationToken);

    /// <summary>Scans that covered the identifier (its own scans and organisation-wide ones), newest first.</summary>
    Task<IReadOnlyList<WatchListScanRow>> ListScansAsync(Guid identifierId, int max, CancellationToken cancellationToken);

    Task<IReadOnlyList<WatchListCheckCount>> CountAlertsByCheckAsync(WatchListTarget target, CancellationToken cancellationToken);

    Task<PagedResult<WatchListFindingDto>> ListFindingsAsync(WatchListTarget target, WatchListFindingQuery query, CancellationToken cancellationToken);

    /// <summary>Findings under the identifier (open and resolved) counted per module and severity.</summary>
    Task<IReadOnlyList<WatchListFindingCountRow>> CountFindingsByModuleAsync(WatchListTarget target, CancellationToken cancellationToken);

    /// <summary>
    /// Open results of the certificate, firewall, header and admin-page checks on hosts under the identifier, with
    /// their evidence (at most a safe number of rows).
    /// </summary>
    Task<IReadOnlyList<WatchListWebCheckRow>> ListWebChecksAsync(WatchListTarget target, CancellationToken cancellationToken);

    /// <summary>The module catalogue: names, pages and icons.</summary>
    Task<IReadOnlyList<WatchListModuleInfo>> ListModulesAsync(CancellationToken cancellationToken);

    /// <summary>Host names of the organisation that point at <paramref name="ip"/> (IP address identifiers).</summary>
    Task<PagedResult<WatchListLinkedHostDto>> ListHostsOnAddressAsync(string ip, WatchListLinkedHostQuery query, CancellationToken cancellationToken);
}

// ── DTOs ───────────────────────────────────────────────────────────────────────────────────────────────

public sealed record WatchListProfileDto(
    WatchListItemDto Identifier,
    WatchListHostDto? Host,
    WatchListWhoisDto? Whois,
    WatchListDnsDto Dns,
    int WebHosts,
    WatchListScanHealthDto ScanHealth,
    IReadOnlyList<WatchListCheckCount> AlertsByCheck)
{
    /// <summary>Network and place of an IP address identifier (shared IP location cache).</summary>
    public WatchListLocation? Location { get; init; }

    /// <summary>Every DNS record of a domain as collected by the last scan (null until collected).</summary>
    public WatchListDnsRecordsDto? DnsRecords { get; init; }
}

/// <summary>The DNS records of a host and when they were collected.</summary>
public sealed record WatchListDnsRecordsDto(IReadOnlyList<DnsRecordEntry> Records, DateTimeOffset CheckedAt);

/// <summary>A domain or subdomain of the organisation that resolves to an IP address identifier.</summary>
public sealed record WatchListLinkedHostDto(string Name, string RootDomain, AssetState State, DateTimeOffset FirstSeenAt, DateTimeOffset LastSeenAt);

public sealed class WatchListLinkedHostQuery : PagedQuery
{
}

public sealed class WatchListLinkedHostQueryValidator : PagedQueryValidator<WatchListLinkedHostQuery>
{
    public WatchListLinkedHostQueryValidator()
    {
        RuleFor(x => x.Sort).Null().WithMessage("This list is always sorted by name.");
    }
}

public sealed record WatchListHostDto(
    AssetState State,
    IReadOnlyList<string> Addresses,
    IReadOnlyList<string> CnameChain,
    bool Wildcard,
    int? HttpStatus,
    int? HttpsStatus,
    bool? HttpsRedirect,
    string? Title,
    string? Server,
    string? TlsIssuer,
    DateTimeOffset? TlsExpiresAt,
    DateTimeOffset? ProbedAt);

public sealed record WatchListWhoisDto(
    string? Registrar,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? ExpiresAt,
    bool? DnssecSigned,
    bool? PrivacyEnabled,
    IReadOnlyList<string> NameServers);

public sealed record WatchListDnsDto(IReadOnlyList<string> A, IReadOnlyList<string> Aaaa, IReadOnlyList<string> Cname, IReadOnlyList<string> Ns);

public sealed record WatchListScanRow(string ModuleCode, string? SubModuleCode, ScanStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt);

/// <param name="LastStatus">Status of the latest finished scan, or null when none has finished.</param>
public sealed record WatchListScanHealthDto(ScanStatus? LastStatus, DateTimeOffset? LastFinishedAt, int ScansLast30Days);

public sealed record WatchListCheckCount(string ModuleCode, string SubModuleCode, int Count);

public sealed record WatchListFindingDto(
    Guid Id,
    string Reference,
    string ModuleCode,
    string SubModuleCode,
    string Title,
    string? Note,
    FindingSeverity Severity,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);

/// <summary>One line of the asset's history (newest first). Kind: added, verified, scan or discovered.</summary>
public sealed record WatchListEventDto(DateTimeOffset At, string Kind, string Text, string? Status = null);

// ── Queries ────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>Open alerts on one asset: most severe first, then most recently seen.</summary>
public sealed class WatchListFindingQuery : PagedQuery
{
    public const int MaxChecks = 6;

    public FindingSeverity? Severity { get; init; }

    /// <summary>Only these checks, as "module/sub-module" pairs separated by commas (e.g. <c>surfacewatch/open-ports</c>).</summary>
    public string? Checks { get; init; }

    /// <summary>Only this module's findings (module code, e.g. <c>vulnintel</c>).</summary>
    public string? Module { get; init; }

    /// <summary>The parsed <see cref="Checks"/> (empty = every check). Call after validation.</summary>
    public IReadOnlyList<(string Module, string SubModule)> ParsedChecks() =>
        string.IsNullOrWhiteSpace(Checks)
            ? []
            : Checks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(c => c.Split('/'))
                .Select(p => (p[0], p[1]))
                .ToList();
}

public sealed partial class WatchListFindingQueryValidator : PagedQueryValidator<WatchListFindingQuery>
{
    public WatchListFindingQueryValidator()
    {
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Sort).Null().WithMessage("This list is always sorted by severity.");
        RuleFor(x => x.Module)
            .Matches(ModulePattern())
            .When(x => x.Module is not null)
            .WithMessage("Module must be a module code.");
        RuleFor(x => x.Checks)
            .Must(BeValidChecks)
            .WithMessage($"Checks must be up to {WatchListFindingQuery.MaxChecks} module/sub-module codes.");
    }

    private static bool BeValidChecks(string? checks)
    {
        if (checks is null)
        {
            return true;
        }

        var parts = checks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return checks.Length <= 400
            && parts.Length is > 0 and <= WatchListFindingQuery.MaxChecks
            && parts.All(p => CheckPattern().IsMatch(p));
    }

    [GeneratedRegex("^[a-z0-9-]{1,50}/[a-z0-9-]{1,50}$", RegexOptions.CultureInvariant)]
    private static partial Regex CheckPattern();

    [GeneratedRegex("^[a-z0-9-]{1,50}$", RegexOptions.CultureInvariant)]
    private static partial Regex ModulePattern();
}
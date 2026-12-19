using System.Linq.Expressions;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.BrandGuard;
using SolvoSky.Easm.Application.Modules.InfraSight;
using SolvoSky.Easm.Application.Modules.MailShield;
using SolvoSky.Easm.Application.Modules.RepuTrac;
using SolvoSky.Easm.Application.Modules.SurfaceWatch;
using SolvoSky.Easm.Application.Modules.VulnIntel;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Persistence.Querying;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Findings;

/// <summary>A finding joined with its asset and (for domains) its WHOIS record. Query shape only.</summary>
internal sealed class FindingSource
{
    public required Finding Finding { get; init; }

    public required Asset Asset { get; init; }

    public WhoisRecord? Whois { get; init; }
}

/// <summary>
/// Findings of the current organisation. Every root query goes through the tenant filter (no IgnoreQueryFilters),
/// so another organisation's finding is simply not found.
/// </summary>
internal sealed class FindingQueries(EasmDbContext db) : IFindingQueries
{
    private const int TimelineDays = 30;
    private const int MaxGroupValues = 20;

    /// <summary>Evidence rows read for the KPI groups of one sub-module page, and values kept per facet.</summary>
    private const int MaxEvidenceRows = 20_000;
    private const int MaxFacetValues = 500;

    /// <summary>
    /// Rows a search or column filter looks through (newest first). Search and filters match the values the table
    /// shows, which are shaped in code (FindingColumns), so they run over the organisation's rows of one sub-module.
    /// </summary>
    private const int MaxMatchRows = 20_000;

    private static readonly Dictionary<string, Expression<Func<FindingSource, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = s => s.Finding.Reference,
        ["detected"] = s => s.Finding.FirstSeenAt,
        ["lastSeen"] = s => s.Finding.LastSeenAt,
        ["severity"] = s => s.Finding.Severity,
        ["status"] = s => s.Finding.Status,
        ["subdomain"] = s => s.Asset.Value,
        ["domain"] = s => s.Asset.Value,
        ["asset"] = s => s.Asset.Value,
        ["state"] = s => s.Asset.State,
        ["registrar"] = s => s.Whois!.Registrar,
        ["remainingDays"] = s => s.Whois!.ExpiresAt,
        ["privacy"] = s => s.Whois!.PrivacyEnabled,
        ["expiresAt"] = s => s.Whois!.ExpiresAt,
        ["registeredAt"] = s => s.Whois!.RegisteredAt,
        ["issuedBy"] = s => s.Asset.TlsIssuer,
    };

    public async Task<PagedResult<FindingRawRow>> ListAsync(string moduleCode, string subModuleCode, FindingListQuery query, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = await MatchingAsync(Filtered(moduleCode, subModuleCode, query, today), query, today, cancellationToken).ConfigureAwait(false);
        var sort = SortSpec.Parse(query.Sort, FindingListQuery.SortFields, "-severity,-detected");
        var page = query.ToPageRequest();

        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        List<FindingRawRow> items = total <= page.Skip
            ? []
            : await Rows(source.ApplySort(sort, Sort).Skip(page.Skip).Take(page.PageSize)).ToListAsync(cancellationToken).ConfigureAwait(false);
        items = await WithLocationsAsync(items, cancellationToken).ConfigureAwait(false);

        return new PagedResult<FindingRawRow>(items, page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<FindingRawRow>> ExportAsync(string moduleCode, string subModuleCode, FindingListQuery query, DateOnly today, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var sort = SortSpec.Parse(query.Sort, FindingListQuery.SortFields, "-severity,-detected");
        var source = await MatchingAsync(Filtered(moduleCode, subModuleCode, query, today), query, today, cancellationToken).ConfigureAwait(false);
        var rows = await Rows(source.ApplySort(sort, Sort).Take(Math.Clamp(max, 1, 50_000)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return await WithLocationsAsync(rows, cancellationToken).ConfigureAwait(false);
    }

    public async Task<FindingSummaryDto> SummaryAsync(string moduleCode, string subModuleCode, DateOnly today, CancellationToken cancellationToken)
    {
        var oneRowPerHost = subModuleCode == ScanModules.HistoricIp;
        var namesOnly = subModuleCode == ScanModules.SubdomainMapper;
        var unsafeOnly = subModuleCode == ScanModules.SubdomainTakeover;
        var findings = db.Findings.AsNoTracking().Where(f => f.ModuleCode == moduleCode && f.SubModuleCode == subModuleCode
            && (!oneRowPerHost || f.Key == string.Empty)
            && (!unsafeOnly || f.Severity != FindingSeverity.Low)
            && (!namesOnly || db.Assets.Any(a => a.Id == f.AssetId && a.Kind != AssetKind.IpAddress
                && a.State != AssetState.Inactive && (a.HttpStatus != null || a.HttpsStatus != null))));
        var groups = new Dictionary<string, IReadOnlyList<CountDto>>(StringComparer.Ordinal);

        // Vulnerabilities: the cards say what is left to fix, so a fixed or accepted CVE no longer counts as Critical.
        var counted = subModuleCode == ScanModules.Vulnerabilities ? findings.Where(f => f.Status == FindingStatus.Open) : findings;

        var total = await findings.LongCountAsync(cancellationToken).ConfigureAwait(false);

        var byStatus = await findings.GroupBy(f => f.Status).Select(g => new { g.Key, Count = g.LongCount() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        groups["status"] = byStatus.OrderByDescending(g => g.Count).Select(g => new CountDto(FindingColumns.StatusLabel(g.Key), g.Count)).ToList();

        var bySeverity = await counted.GroupBy(f => f.Severity).Select(g => new { g.Key, Count = g.LongCount() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        groups["severity"] = bySeverity.OrderByDescending(g => g.Key).Select(g => new CountDto(g.Key.ToString().ToLowerInvariant(), g.Count)).ToList();

        // Discovered per day (India dates), last 30 days.
        var since = FindingColumns.DayStart(today, -(TimelineDays - 1));
        var firstSeen = await findings.Where(f => f.FirstSeenAt >= since).Select(f => f.FirstSeenAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        groups["detected"] = firstSeen
            .GroupBy(FindingColumns.IstDate)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CountDto(g.Key, g.LongCount()))
            .ToList();

        switch (subModuleCode)
        {
            case ScanModules.SubdomainMapper:
                var assets = findings.Join(db.Assets, f => f.AssetId, a => a.Id, (f, a) => a);
                var byState = await assets.GroupBy(a => a.State).Select(g => new { g.Key, Count = g.LongCount() }).ToListAsync(cancellationToken).ConfigureAwait(false);
                groups["state"] = byState.OrderByDescending(g => g.Count).Select(g => new CountDto(g.Key.ToString(), g.Count)).ToList();
                break;

            case ScanModules.WhoisWatchGuard:
                // One row per verified domain: small enough to work out in memory.
                var whois = await Joined()
                    .Where(s => s.Finding.ModuleCode == moduleCode && s.Finding.SubModuleCode == subModuleCode)
                    .Select(s => new
                    {
                        Registrar = s.Whois == null ? null : s.Whois.Registrar,
                        ExpiresAt = s.Whois == null ? null : s.Whois.ExpiresAt,
                        PrivacyEnabled = s.Whois == null ? null : s.Whois.PrivacyEnabled,
                    })
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                groups["expiryBand"] = Count(whois.Select(w => FindingColumns.BandLabel(FindingColumns.Band(FindingColumns.RemainingDays(w.ExpiresAt, today)))));
                groups["privacy"] = Count(whois.Select(w => FindingColumns.PrivacyLabel(w.PrivacyEnabled)));
                groups["registrar"] = Count(whois.Select(w => w.Registrar ?? "Unknown"));
                break;

            case ScanModules.EmailSpoofing:
                await AddEvidenceGroupsAsync(groups, findings, EmailSpoofingColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.MailSecurity:
                await AddEvidenceGroupsAsync(groups, findings, MailSecurityColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.BimiRecords:
                await AddEvidenceGroupsAsync(groups, findings, BimiRecordsColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.TechStack:
                await AddEvidenceGroupsAsync(groups, findings, TechStackColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.HistoricIp:
                await AddEvidenceGroupsAsync(groups, findings, HistoricIpColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.HeaderHealth:
                await AddEvidenceGroupsAsync(groups, findings, HeaderHealthColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.CertPulse:
                await AddEvidenceGroupsAsync(groups, findings, CertPulseColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.OpenPorts:
                await AddEvidenceGroupsAsync(groups, findings, OpenPortsColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.SubdomainTakeover:
                await AddEvidenceGroupsAsync(groups, findings, SubdomainTakeoverColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.Waflyzer:
                await AddEvidenceGroupsAsync(groups, findings, WaflyzerColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.IpReputation:
                await AddEvidenceGroupsAsync(groups, findings, IpReputationColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.DomainReputation:
                await AddEvidenceGroupsAsync(groups, findings, DomainReputationColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.Vulnerabilities:
                await AddEvidenceGroupsAsync(groups, counted, VulnerabilitiesColumns.Groups, cancellationToken).ConfigureAwait(false);
                var known = await counted.Select(f => f.FirstSeenAt).Take(MaxEvidenceRows).ToListAsync(cancellationToken).ConfigureAwait(false);
                groups[VulnerabilitiesColumns.AgeGroup] = Count(known.Select(k => VulnerabilitiesColumns.AgeBand(k, today)));
                break;

            case ScanModules.LibraryScanner:
                await AddEvidenceGroupsAsync(groups, findings, LibraryScannerColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.AdminPortal:
                await AddEvidenceGroupsAsync(groups, findings, AdminPortalColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.AppMisconfig:
                await AddEvidenceGroupsAsync(groups, findings, AppMisconfigColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;

            case ScanModules.DomainImpersonation:
                await AddEvidenceGroupsAsync(groups, findings, DomainImpersonationColumns.Groups, cancellationToken).ConfigureAwait(false);
                break;
        }

        var lastScan = (await RecentScansAsync(moduleCode, 1, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
        return new FindingSummaryDto(total, groups, lastScan);
    }

    /// <summary>
    /// KPI and chart groups of an evidence-based sub-module: the status line of each result ("summary") and the
    /// sub-module's own groups (category, version state …), read from the stored evidence.
    /// </summary>
    private static async Task AddEvidenceGroupsAsync(
        Dictionary<string, IReadOnlyList<CountDto>> groups,
        IQueryable<Finding> findings,
        IReadOnlySet<string> owned,
        CancellationToken cancellationToken)
    {
        var evidence = await findings.Select(f => f.Evidence).Take(MaxEvidenceRows).ToListAsync(cancellationToken).ConfigureAwait(false);
        groups["summary"] = Count(evidence.Select(EvidenceColumns.Summary));
        foreach (var facet in evidence.SelectMany(e => EvidenceColumns.Facets(e, owned)).GroupBy(f => f.Key, StringComparer.Ordinal))
        {
            groups.TryAdd(facet.Key, Count(facet.SelectMany(f => f.Value), MaxFacetValues));
        }
    }

    public async Task<FindingDetailSource?> GetAsync(Guid findingId, DateOnly today, CancellationToken cancellationToken)
    {
        var source = Joined().Where(s => s.Finding.Id == findingId);
        var row = await Rows(source).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        var item = await source
            .Select(s => new
            {
                s.Finding.Type,
                s.Finding.AutoResolvedAt,
                s.Finding.StatusChangedAt,
                ChangedBy = s.Finding.StatusChangedBy == null
                    ? null
                    : db.Users.Where(u => u.Id == s.Finding.StatusChangedBy).Select(u => u.DisplayName).FirstOrDefault(),
                s.Asset,
                s.Whois,
            })
            .AsNoTracking()
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        var a = item.Asset;
        var asset = new AssetEvidenceDto(
            a.Kind, a.Value, a.RootDomain, a.State, a.FirstSeenAt, a.LastSeenAt, a.LastCheckedAt,
            a.Sources, a.Addresses, a.CnameChain, a.IsWildcard, a.DanglingCname, a.HasNonPublicAddress,
            a.HttpStatus, a.HttpsStatus, a.HttpsRedirect, a.HttpTitle, a.HttpServer, a.ProbeError, a.ProbedAt);

        WhoisEvidenceDto? whois = null;
        if (item.Whois is { } w)
        {
            var remaining = FindingColumns.RemainingDays(w.ExpiresAt, today);
            whois = new WhoisEvidenceDto(
                w.Domain, w.Source, w.Server, w.Registrar, w.RegistrarIanaId, w.RegisteredAt, w.RegistryUpdatedAt, w.ExpiresAt,
                remaining, FindingColumns.Band(remaining), w.StatusCodes, w.NameServers, w.PrivacyEnabled, w.DnssecSigned,
                w.HasTransferLock, w.FetchedAt, w.PreviousRegistrar, w.PreviousNameServers, w.RegistrarChangedAt, w.NameServersChangedAt);
        }

        return new FindingDetailSource(row, item.Type, item.AutoResolvedAt, item.StatusChangedAt, item.ChangedBy, asset, whois);
    }

    public async Task<FindingHistoryDto?> HistoryAsync(Guid findingId, int maxChanges, CancellationToken cancellationToken)
    {
        var finding = await db.Findings.AsNoTracking()
            .Where(f => f.Id == findingId)
            .Select(f => new { f.AssetId, f.Key, f.Evidence })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (finding is null)
        {
            return null;
        }

        var scans = db.FindingScans.AsNoTracking().Where(l => l.FindingId == findingId);
        var seenInScans = await scans.CountAsync(cancellationToken).ConfigureAwait(false);
        var firstSeen = await scans.MinAsync(l => (DateTimeOffset?)l.SeenAt, cancellationToken).ConfigureAwait(false);

        var changes = await db.AssetObservations.AsNoTracking()
            .Where(o => o.AssetId == finding.AssetId)
            .OrderByDescending(o => o.ObservedAt)
            .Take(Math.Clamp(maxChanges, 1, 1000))
            .Select(o => new { o.Id, o.Kind, o.Data, o.ScanJobId, o.ObservedAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new FindingHistoryDto(
            finding.Key,
            finding.Evidence is null ? null : ParseJson(finding.Evidence),
            seenInScans,
            firstSeen,
            changes.Select(c => new AssetChangeDto(c.Id, c.Kind, ParseJson(c.Data), c.ScanJobId, c.ObservedAt)).ToList());
    }

    /// <summary>Stored JSON (written by our serializer) as a detached element for the response.</summary>
    private static JsonElement ParseJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public async Task<IReadOnlyList<FindingEventDto>> EventsAsync(Guid findingId, CancellationToken cancellationToken) =>
        await db.FindingEvents
            .AsNoTracking()
            .Where(e => e.FindingId == findingId)
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(1000)
            .Select(e => new FindingEventDto(
                e.Id,
                e.Kind,
                e.ActorId == null ? null : db.Users.Where(u => u.Id == e.ActorId).Select(u => u.DisplayName).FirstOrDefault(),
                e.FromValue,
                e.ToValue,
                e.Text,
                e.CreatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ScanBriefDto>> RecentScansAsync(string? moduleCode, int take, CancellationToken cancellationToken)
    {
        var scans = db.ScanJobs.AsNoTracking().Where(s => s.Status != ScanStatus.Skipped);
        if (moduleCode is not null)
        {
            scans = scans.Where(s => s.ModuleCode == moduleCode);
        }

        return await scans
            .OrderByDescending(s => s.CreatedAt)
            .Take(Math.Clamp(take, 1, 100))
            .Select(s => new ScanBriefDto(
                s.Id,
                s.ModuleCode,
                s.SubModuleCode,
                s.Trigger,
                s.Status,
                s.Status == ScanStatus.Succeeded || s.Status == ScanStatus.Partial
                    ? 100
                    : s.TargetsTotal == 0 ? 0 : s.TargetsDone * 100 / s.TargetsTotal,
                s.CreatedAt,
                s.StartedAt,
                s.FinishedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private IQueryable<FindingSource> Joined() =>
        from f in db.Findings.AsNoTracking()
        join a in db.Assets.AsNoTracking() on f.AssetId equals a.Id
        join w in db.WhoisRecords.AsNoTracking() on a.Id equals w.AssetId into whois
        from w in whois.DefaultIfEmpty()
        select new FindingSource { Finding = f, Asset = a, Whois = w };

    private IQueryable<FindingSource> Filtered(string moduleCode, string subModuleCode, FindingListQuery query, DateOnly today)
    {
        // IP Tracking shows one row per host (no key); per-address rows of the earlier layout are history only.
        // Subdomain Mapper lists running host names only: resolving now and answering on HTTP or HTTPS (an IP address
        // row from an earlier version, a name that stopped resolving or a host that does not answer is not shown).
        var oneRowPerHost = subModuleCode == ScanModules.HistoricIp;
        // Dead Domain lists unsafe hosts only (Vulnerable / Dangling); a Safe row of an earlier version is not shown.
        var namesOnly = subModuleCode == ScanModules.SubdomainMapper;
        var unsafeOnly = subModuleCode == ScanModules.SubdomainTakeover;
        var source = Joined().Where(s => s.Finding.ModuleCode == moduleCode && s.Finding.SubModuleCode == subModuleCode
            && (!oneRowPerHost || s.Finding.Key == string.Empty)
            && (!unsafeOnly || s.Finding.Severity != FindingSeverity.Low)
            && (!namesOnly || (s.Asset.Kind != AssetKind.IpAddress && s.Asset.State != AssetState.Inactive
                && (s.Asset.HttpStatus != null || s.Asset.HttpsStatus != null))));

        if (query.Ids is { Length: > 0 } selected)
        {
            var ids = selected.ToList();
            source = source.Where(s => ids.Contains(s.Finding.Id));
        }

        if (query.Status is { } status)
        {
            source = source.Where(s => s.Finding.Status == status);
        }

        if (query.Severity is { } severity)
        {
            source = source.Where(s => s.Finding.Severity == severity);
        }

        if (query.State is { } state)
        {
            source = source.Where(s => s.Asset.State == state);
        }

        if (query.ExpiryBand is { } band)
        {
            var critical = FindingColumns.DayStart(today, FindingColumns.CriticalDays);
            var warning = FindingColumns.DayStart(today, FindingColumns.WarningDays);
            source = band switch
            {
                ExpiryBand.Critical => source.Where(s => s.Whois != null && s.Whois.ExpiresAt != null && s.Whois.ExpiresAt < critical),
                ExpiryBand.Warning => source.Where(s => s.Whois != null && s.Whois.ExpiresAt >= critical && s.Whois.ExpiresAt < warning),
                ExpiryBand.Healthy => source.Where(s => s.Whois != null && s.Whois.ExpiresAt >= warning),
                _ => source.Where(s => s.Whois == null || s.Whois.ExpiresAt == null),
            };
        }

        return source;
    }

    /// <summary>
    /// Search and column filters on what the table shows: every column value (IPs, ports, services, technologies,
    /// locations, check results …), the Alert ID, status and severity. The rows of the sub-module are shaped like the
    /// table (FindingColumns) and matched in code; the matching IDs then go back to SQL for sorting and paging.
    /// </summary>
    private async Task<IQueryable<FindingSource>> MatchingAsync(IQueryable<FindingSource> source, FindingListQuery query, DateOnly today, CancellationToken cancellationToken)
    {
        var search = query.Search?.Trim();
        var filters = FindingSearch.Parse(query.Filter);
        if (string.IsNullOrEmpty(search) && filters.Count == 0)
        {
            return source;
        }

        var rows = await Rows(source.OrderByDescending(s => s.Finding.LastSeenAt).Take(MaxMatchRows)).ToListAsync(cancellationToken).ConfigureAwait(false);
        rows = await WithLocationsAsync(rows, cancellationToken).ConfigureAwait(false);
        var ids = rows
            .Where(r => FindingSearch.Matches(r, FindingColumns.Data(r, today), search, filters))
            .Select(r => r.FindingId)
            .ToList();
        return source.Where(s => ids.Contains(s.Finding.Id));
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<CountDto>>> FilterOptionsAsync(string moduleCode, string subModuleCode, IReadOnlyCollection<string> keys, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var source = Filtered(moduleCode, subModuleCode, new FindingListQuery(), today);
        var rows = await Rows(source.OrderByDescending(s => s.Finding.LastSeenAt).Take(MaxMatchRows)).ToListAsync(cancellationToken).ConfigureAwait(false);
        rows = await WithLocationsAsync(rows, cancellationToken).ConfigureAwait(false);
        return FindingSearch.Options(rows.Select(r => FindingColumns.Data(r, today)), keys);
    }

    /// <summary>
    /// Hosting location of WHOIS WatchGuard domains ("City, Country") from the IP location cache: the domain's own
    /// address (resolved by WHOIS WatchGuard), else the apex host proven by the Subdomain Mapper. While an address is
    /// not located yet the column says so instead of staying blank. One query per page, not one per row.
    /// </summary>
    /// <summary>
    /// Domain Impersonation rows without a country in their evidence (scanned before it was looked up): the country of
    /// their first address from results.ip_locations, if it is located by now (the Worker locates them every 15 minutes).
    /// </summary>
    private async Task<List<FindingRawRow>> WithCountriesAsync(List<FindingRawRow> rows, CancellationToken cancellationToken)
    {
        var ipOf = new Dictionary<Guid, string>();
        foreach (var row in rows.Where(r => r.SubModuleCode == ScanModules.DomainImpersonation))
        {
            if (!DomainImpersonationColumns.IsCountryCode(EvidenceColumns.ColumnText(row.Evidence, "location"))
                && IpGeolocationRefresher.Canonical(DomainImpersonationColumns.FirstAddress(EvidenceColumns.ColumnText(row.Evidence, "ip")) ?? string.Empty) is { } ip)
            {
                ipOf[row.FindingId] = ip;
            }
        }

        // IP History rows scanned before the country code was stored: the country of their current address.
        foreach (var row in rows.Where(r => r.SubModuleCode == ScanModules.HistoricIp))
        {
            if (!DomainImpersonationColumns.IsCountryCode(EvidenceColumns.ColumnText(row.Evidence, "countryCode"))
                && IpGeolocationRefresher.Canonical(HistoricIpColumns.FirstAddress(EvidenceColumns.ColumnText(row.Evidence, "ip")) ?? string.Empty) is { } ip)
            {
                ipOf[row.FindingId] = ip;
            }
        }

        if (ipOf.Count == 0)
        {
            return rows;
        }

        var ips = ipOf.Values.Distinct(StringComparer.Ordinal).ToList();
        var countries = await db.IpLocations.AsNoTracking()
            .Where(l => ips.Contains(l.Ip) && !l.Failed && l.CountryCode != null)
            .Select(l => new { l.Ip, l.CountryCode, l.Country })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var byIp = countries.ToDictionary(c => c.Ip, StringComparer.Ordinal);
        return rows.Select(r => ipOf.TryGetValue(r.FindingId, out var ip) && byIp.TryGetValue(ip, out var c)
            ? r with { CountryCode = c.CountryCode, CountryName = c.Country }
            : r).ToList();
    }

    private async Task<List<FindingRawRow>> WithLocationsAsync(List<FindingRawRow> rows, CancellationToken cancellationToken)
    {
        rows = await WithCountriesAsync(rows, cancellationToken).ConfigureAwait(false);
        var whoisRows = rows.Where(r => r.SubModuleCode == ScanModules.WhoisWatchGuard).ToList();
        if (whoisRows.Count == 0)
        {
            return rows;
        }

        static string? FirstPublic(IEnumerable<string> addresses) =>
            addresses.Select(IpGeolocationRefresher.Canonical).FirstOrDefault(ip => ip is not null);

        var addressOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in whoisRows)
        {
            if (FirstPublic(row.Addresses) is { } own)
            {
                addressOf[row.AssetValue] = own;
            }
        }

        var missing = whoisRows.Select(r => r.AssetValue).Where(d => !addressOf.ContainsKey(d)).Distinct(StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            var hosts = await db.Assets.AsNoTracking()
                .Where(a => a.Kind == AssetKind.Subdomain && missing.Contains(a.Value) && a.State != AssetState.Inactive)
                .Select(a => new { a.Value, a.Addresses })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var host in hosts)
            {
                if (!addressOf.ContainsKey(host.Value) && FirstPublic(host.Addresses) is { } ip)
                {
                    addressOf[host.Value] = ip;
                }
            }
        }

        var ips = addressOf.Values.Distinct(StringComparer.Ordinal).ToList();
        var placeByIp = new Dictionary<string, string>(StringComparer.Ordinal);
        var countryByIp = new Dictionary<string, (string Code, string? Name)>(StringComparer.Ordinal);
        if (ips.Count > 0)
        {
            var places = await db.IpLocations.AsNoTracking()
                .Where(l => ips.Contains(l.Ip))
                .Select(l => new { l.Ip, l.City, l.Country, l.CountryCode, l.Failed })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var p in places)
            {
                placeByIp[p.Ip] = p.Failed
                    ? "Location unknown"
                    : string.Join(", ", new[] { p.City, p.Country }.Where(x => !string.IsNullOrWhiteSpace(x)));
                if (!p.Failed && p.CountryCode is { Length: 2 } code)
                {
                    countryByIp[p.Ip] = (code.ToUpperInvariant(), p.Country);
                }
            }
        }

        return rows.Select(r =>
        {
            if (r.SubModuleCode != ScanModules.WhoisWatchGuard)
            {
                return r;
            }

            var location = !addressOf.TryGetValue(r.AssetValue, out var ip)
                ? "No public website"
                : placeByIp.TryGetValue(ip, out var place) && place.Length > 0 ? place : "Locating…";
            return ip is not null && countryByIp.TryGetValue(ip, out var country)
                ? r with { Location = location, CountryCode = country.Code, CountryName = country.Name }
                : r with { Location = location };
        }).ToList();
    }

    private IQueryable<FindingRawRow> Rows(IQueryable<FindingSource> source) =>
        source.Select(s => new FindingRawRow(
            s.Finding.Id,
            s.Finding.Reference,
            s.Finding.ModuleCode,
            s.Finding.SubModuleCode,
            s.Finding.Severity,
            s.Finding.Status,
            s.Finding.Title,
            s.Finding.Note,
            s.Finding.FirstSeenAt,
            s.Finding.LastSeenAt,
            db.FindingEvents.Count(e => e.FindingId == s.Finding.Id && e.Kind == FindingEventKind.Comment),
            s.Asset.Value,
            s.Asset.State,
            s.Asset.Addresses,
            s.Whois == null ? null : s.Whois.Registrar,
            s.Whois == null ? null : s.Whois.RegisteredAt,
            s.Whois == null ? null : s.Whois.ExpiresAt,
            s.Whois == null ? null : s.Whois.PrivacyEnabled)
        {
            RootDomain = s.Asset.RootDomain,
            TlsIssuer = s.Asset.TlsIssuer,
            // Modules whose table columns come from the scan evidence (JSON on the finding).
            // Tech Stack and Historic IP (Asset Radar, formerly InfraSight) read the evidence; Subdomain Mapper and WHOIS do not.
            Evidence = s.Finding.ModuleCode == ScanModules.MailShield || s.Finding.SubModuleCode == ScanModules.TechStack
                || s.Finding.SubModuleCode == ScanModules.HistoricIp || s.Finding.ModuleCode == ScanModules.SurfaceWatch
                || s.Finding.ModuleCode == ScanModules.RepuTrac || s.Finding.ModuleCode == ScanModules.VulnIntel
                || s.Finding.ModuleCode == ScanModules.BrandGuard
                ? s.Finding.Evidence
                : null,
        });

    private static List<CountDto> Count(IEnumerable<string> values, int max = MaxGroupValues) =>
        values
            .GroupBy(v => v, StringComparer.Ordinal)
            .Select(g => new CountDto(g.Key, g.LongCount()))
            .OrderByDescending(c => c.Value)
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .Take(max)
            .ToList();
}

/// <summary>Tracked findings of the current organisation for triage and comments.</summary>
internal sealed class FindingStore(EasmDbContext db) : IFindingStore
{
    public Task<Finding?> FindAsync(Guid findingId, CancellationToken cancellationToken) =>
        db.Findings.SingleOrDefaultAsync(f => f.Id == findingId, cancellationToken);

    public async Task<IReadOnlyList<Finding>> FindManyAsync(IReadOnlyCollection<Guid> findingIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(findingIds);
        var ids = findingIds.ToList();
        return await db.Findings.Where(f => ids.Contains(f.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Add(FindingEvent findingEvent) => db.FindingEvents.Add(findingEvent);

    public void AddAudit(Domain.Audit.AuditEntry entry) => db.AuditEntries.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>
/// Reads for one Watch List asset's detail page. Assets, findings, WHOIS records and scans go through the tenant
/// filter (current organisation only); the name or address always comes from the organisation's own identifier.
/// </summary>
internal sealed class WatchListProfileQueries(EasmDbContext db) : IWatchListProfileQueries
{
    /// <summary>Upper bound of host names read for one IP address (keeps memory bounded).</summary>
    private const int MaxLinkedHosts = 5_000;
    private const int MaxWebChecks = 500;

    public async Task<WatchListHostDto?> GetHostAsync(string name, CancellationToken cancellationToken)
    {
        var host = await db.Assets.AsNoTracking()
            .Where(a => a.Value == name && (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain || a.Kind == AssetKind.IpAddress))
            .OrderByDescending(a => a.ProbedAt != null)
            .ThenBy(a => a.Kind == AssetKind.Subdomain ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return host is null
            ? null
            : new WatchListHostDto(
                host.State,
                host.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>().Distinct(StringComparer.Ordinal).ToList(),
                host.CnameChain,
                host.IsWildcard,
                host.HttpStatus,
                host.HttpsStatus,
                host.HttpsRedirect,
                host.HttpTitle,
                host.HttpServer,
                host.TlsIssuer,
                host.TlsExpiresAt,
                host.ProbedAt);
    }

    public Task<WatchListWhoisDto?> GetWhoisAsync(string domain, CancellationToken cancellationToken) =>
        db.WhoisRecords.AsNoTracking()
            .Where(w => w.Domain == domain)
            .OrderByDescending(w => w.FetchedAt)
            .Select(w => new WatchListWhoisDto(w.Registrar, w.RegisteredAt, w.ExpiresAt, w.DnssecSigned, w.PrivacyEnabled, w.NameServers))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<WatchListDnsRecordsDto?> GetDnsRecordsAsync(string name, CancellationToken cancellationToken)
    {
        var row = await db.Assets.AsNoTracking()
            .Where(a => (a.Kind == AssetKind.Domain || a.Kind == AssetKind.Subdomain) && a.Value == name && a.DnsCheckedAt != null)
            .OrderByDescending(a => a.DnsCheckedAt)
            .Select(a => new { a.DnsRecords, a.DnsCheckedAt })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return row?.DnsCheckedAt is { } checkedAt ? new WatchListDnsRecordsDto(DnsRecordSet.Deserialize(row.DnsRecords), checkedAt) : null;
    }

    public Task<int> CountWebHostsAsync(string root, CancellationToken cancellationToken) =>
        db.Assets.AsNoTracking()
            .Where(a => a.RootDomain == root
                && (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain)
                && a.State != AssetState.Inactive
                && (a.HttpStatus != null || a.HttpsStatus != null))
            .Select(a => a.Value)
            .Distinct()
            .CountAsync(cancellationToken);

    public async Task<IReadOnlyList<WatchListScanRow>> ListScansAsync(Guid identifierId, int max, CancellationToken cancellationToken) =>
        await db.ScanJobs.AsNoTracking()
            .Where(j => j.IdentifierId == identifierId || j.IdentifierId == null)
            .OrderByDescending(j => j.CreatedAt)
            .Take(max)
            .Select(j => new WatchListScanRow(j.ModuleCode, j.SubModuleCode, j.Status, j.CreatedAt, j.FinishedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<WatchListCheckCount>> CountAlertsByCheckAsync(WatchListTarget target, CancellationToken cancellationToken)
    {
        var rows = await OpenOn(target)
            .GroupBy(f => new { f.ModuleCode, f.SubModuleCode })
            .Select(g => new { g.Key.ModuleCode, g.Key.SubModuleCode, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows
            .OrderByDescending(r => r.Count)
            .Select(r => new WatchListCheckCount(r.ModuleCode, r.SubModuleCode, r.Count))
            .ToList();
    }

    public async Task<PagedResult<WatchListFindingDto>> ListFindingsAsync(WatchListTarget target, WatchListFindingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = OpenOn(target);
        if (query.Severity is { } severity)
        {
            source = source.Where(f => f.Severity == severity);
        }

        if (query.Module is { } module)
        {
            source = source.Where(f => f.ModuleCode == module);
        }

        var checks = query.ParsedChecks().Select(c => $"{c.Module}/{c.SubModule}").ToList();
        if (checks.Count > 0)
        {
            source = source.Where(f => checks.Contains(f.ModuleCode + "/" + f.SubModuleCode));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(f => EF.Functions.ILike(f.Title, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(f.Reference, pattern, Like.EscapeCharacter));
        }

        var page = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        if (total <= page.Skip)
        {
            return new PagedResult<WatchListFindingDto>([], page.Page, page.PageSize, total);
        }

        var items = await source
            .OrderByDescending(f => f.Severity)
            .ThenByDescending(f => f.LastSeenAt)
            .ThenBy(f => f.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(f => new WatchListFindingDto(f.Id, f.Reference, f.ModuleCode, f.SubModuleCode, f.Title, f.Note, f.Severity, f.FirstSeenAt, f.LastSeenAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new PagedResult<WatchListFindingDto>(items, page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<WatchListFindingCountRow>> CountFindingsByModuleAsync(WatchListTarget target, CancellationToken cancellationToken)
    {
        var rows = await On(target)
            .GroupBy(f => new { f.ModuleCode, Open = f.Status == FindingStatus.Open, f.Severity })
            .Select(g => new { g.Key.ModuleCode, g.Key.Open, g.Key.Severity, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(r => new WatchListFindingCountRow(r.ModuleCode, r.Open, r.Severity, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<WatchListWebCheckRow>> ListWebChecksAsync(WatchListTarget target, CancellationToken cancellationToken)
    {
        string[] checks = [ScanModules.CertPulse, ScanModules.Waflyzer, ScanModules.HeaderHealth, ScanModules.AdminPortal];
        return await OpenOn(target)
            .Where(f => f.ModuleCode == ScanModules.SurfaceWatch && checks.Contains(f.SubModuleCode))
            .Join(db.Assets.AsNoTracking(), f => f.AssetId, a => a.Id, (f, a) => new { f.SubModuleCode, a.Value, f.Severity, f.Evidence, f.LastSeenAt })
            .OrderByDescending(x => x.LastSeenAt)
            .Take(MaxWebChecks)
            .Select(x => new WatchListWebCheckRow(x.SubModuleCode, x.Value, x.Severity, x.Evidence))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<WatchListModuleInfo>> ListModulesAsync(CancellationToken cancellationToken) =>
        await db.ModuleDefinitions.AsNoTracking()
            .Select(m => new WatchListModuleInfo(m.Code, m.Name, m.RouteKey, m.IconKey, m.DisplayOrder))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<PagedResult<WatchListLinkedHostDto>> ListHostsOnAddressAsync(string ip, WatchListLinkedHostQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await db.Assets.AsNoTracking()
            .Where(a => (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain) && a.Addresses.Contains(ip))
            .OrderBy(a => a.Value)
            .Take(MaxLinkedHosts)
            .Select(a => new { a.Value, a.RootDomain, a.Kind, a.State, a.FirstSeenAt, a.LastSeenAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var search = query.Search?.Trim();
        var hosts = rows
            .GroupBy(a => a.Value, StringComparer.Ordinal)
            .Select(g => g.OrderBy(a => a.Kind == AssetKind.Subdomain ? 0 : 1).First())
            .Where(a => string.IsNullOrEmpty(search) || a.Value.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(a => new WatchListLinkedHostDto(a.Value, a.RootDomain, a.State, a.FirstSeenAt, a.LastSeenAt))
            .ToList();

        var page = query.ToPageRequest();
        return new PagedResult<WatchListLinkedHostDto>(hosts.Skip(page.Skip).Take(page.PageSize).ToList(), page.Page, page.PageSize, hosts.Count);
    }

    /// <summary>Open findings under the identifier (see <see cref="On"/>).</summary>
    private IQueryable<Finding> OpenOn(WatchListTarget target) => On(target).Where(f => f.Status == FindingStatus.Open);

    /// <summary>
    /// Findings (open or not) on assets found under the identifier – same rule as the Watch List counts
    /// (<see cref="WatchListInsights.BelongsTo"/>): its own assets, its root domain, or the address itself.
    /// </summary>
    private IQueryable<Finding> On(WatchListTarget target)
    {
        var id = (Guid?)target.Id;
        var value = target.Value;
        var isName = WatchListFootprint.IsName(target.Type);
        var isAddress = WatchListFootprint.IsAddress(target.Type);

        var assetIds = db.Assets
            .Where(a => a.IdentifierId == id
                || (isName && a.RootDomain == value)
                || (isAddress && a.Kind == AssetKind.IpAddress && a.Value == value))
            .Select(a => a.Id);

        return db.Findings.AsNoTracking().Where(f => assetIds.Contains(f.AssetId));
    }
}
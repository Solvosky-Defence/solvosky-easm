using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Persistence.Querying;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>
/// Customer Watch List reads. Identifiers and assets go through the tenant filter (current organisation only); the
/// shared IP location cache is only looked up for this organisation's own addresses.
/// </summary>
internal sealed class WatchListQueries(EasmDbContext db) : IWatchListQueries
{
    private const int LocationChunk = 5_000;

    public Task<WatchListTarget?> GetTargetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Identifiers.AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new WatchListTarget(i.Id, i.TypeCode, i.Value, i.Status, i.LastScannedAt, i.CreatedAt, i.ReviewedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken) =>
        db.Organizations.AsNoTracking()
            .Where(o => o.Id == organizationId)
            .Select(o => o.Name)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<WatchListTarget>> ListTargetsAsync(int max, CancellationToken cancellationToken) =>
        await db.Identifiers.AsNoTracking()
            .OrderBy(i => i.TypeCode)
            .ThenBy(i => i.Value)
            .Take(max)
            .Select(i => new WatchListTarget(i.Id, i.TypeCode, i.Value, i.Status, i.LastScannedAt, i.CreatedAt, i.ReviewedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<IReadOnlyList<WatchListHostRow>> ListHostsAsync(IReadOnlyCollection<string> roots, bool includeInactive, CancellationToken cancellationToken) =>
        WatchListHosts.UnderAsync(db, roots, includeInactive, cancellationToken);

    public Task<IReadOnlyList<WatchListHostRow>> ListHostsOnAddressAsync(string ip, int max, CancellationToken cancellationToken) =>
        WatchListHosts.OnAddressAsync(db, ip, max, cancellationToken);

    public Task<IReadOnlyList<WatchListAlertRow>> ListOpenAlertsAsync(IReadOnlyList<WatchListTarget> targets, CancellationToken cancellationToken) =>
        WatchListAlertRows.LoadAsync(db, targets, cancellationToken);

    public Task<IReadOnlyList<WatchListAlertRow>> ListClosedAlertsAsync(IReadOnlyList<WatchListTarget> targets, DateTimeOffset since, CancellationToken cancellationToken) =>
        WatchListAlertRows.LoadClosedAsync(db, targets, since, cancellationToken);

    public async Task<PagedResult<WatchListSubdomainDto>> ListSubdomainsAsync(string root, WatchListSubdomainQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = db.Assets.AsNoTracking()
            .Where(a => a.Kind == AssetKind.Subdomain && a.RootDomain == root && a.Value != root);

        if (query.State is { } state)
        {
            source = source.Where(a => a.State == state);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(a => EF.Functions.ILike(a.Value, pattern, Like.EscapeCharacter));
        }

        var sort = SortSpec.Parse(query.Sort, WatchListSubdomainQuery.SortFields, "name");
        var page = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        if (total <= page.Skip)
        {
            return new PagedResult<WatchListSubdomainDto>([], page.Page, page.PageSize, total);
        }

        var rows = await source.ApplySort(sort, SubdomainSort)
                .Skip(page.Skip)
                .Take(page.PageSize)
                .Select(a => new { a.Id, a.Value, a.State, a.Addresses, a.IsWildcard, a.FirstSeenAt, a.LastSeenAt })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        var items = rows.Select(a => new WatchListSubdomainDto(
            a.Id,
            a.Value,
            a.State,
            a.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>().Distinct(StringComparer.Ordinal).ToList(),
            a.IsWildcard,
            a.FirstSeenAt,
            a.LastSeenAt)).ToList();
        return new PagedResult<WatchListSubdomainDto>(items, page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyDictionary<string, WatchListLocation>> GetLocationsAsync(IReadOnlyCollection<string> ips, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, WatchListLocation>(StringComparer.Ordinal);
        foreach (var chunk in ips.Distinct(StringComparer.Ordinal).Chunk(LocationChunk))
        {
            var rows = await db.IpLocations.AsNoTracking()
                .Where(l => chunk.Contains(l.Ip))
                .Select(l => new { l.Ip, l.Asn, l.Network, l.Country, l.City })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var row in rows)
            {
                result[row.Ip] = new WatchListLocation(row.Asn, row.Network, row.Country, row.City);
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<WatchListItemDto>> ExportIdentifiersAsync(WatchListExportQuery query, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await WatchListIdentifiers.Filter(db.Identifiers.AsNoTracking(), query.Type, query.Group, query.Status, query.Search)
            .OrderBy(i => i.TypeCode)
            .ThenBy(i => i.Value)
            .Take(max)
            .Select(WatchListIdentifiers.Row(db))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return await WatchListCounting.ApplyAsync(db, rows, cancellationToken).ConfigureAwait(false);
    }

    private static readonly Dictionary<string, Expression<Func<Asset, object?>>> SubdomainSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = a => a.Value,
        ["state"] = a => a.State,
        ["firstSeen"] = a => a.FirstSeenAt,
        ["lastSeen"] = a => a.LastSeenAt,
        ["id"] = a => a.Id,
    };
}
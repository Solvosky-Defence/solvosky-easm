using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Findings.Queue;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Findings;

/// <summary>A finding with its asset. Query shape only (member-init, so every filter stays in SQL).</summary>
internal sealed class QueueSource
{
    public required Finding Finding { get; init; }

    public required Asset Asset { get; init; }
}

/// <summary>
/// The Findings page across every allowed module. Findings and assets go through the tenant filter (no
/// IgnoreQueryFilters); users are not tenant-owned, so the assignee list filters on the organisation explicitly.
/// Search, filters, sort and paging run in SQL; only the page's locations are looked up afterwards.
/// </summary>
internal sealed class FindingQueueQueries(EasmDbContext db) : IFindingQueueQueries
{
    /// <summary>Located addresses a place-name search may match (city or country).</summary>
    private const int MaxSearchAddresses = 1_000;

    public async Task<PagedResult<FindingQueueRow>> ListAsync(FindingQueueFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);
        var source = await FilteredAsync(filter, cancellationToken).ConfigureAwait(false);
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        if (total <= page.Skip)
        {
            return new PagedResult<FindingQueueRow>([], page.Page, page.PageSize, total);
        }

        var rows = await Rows(Ordered(source, filter.Sort).Skip(page.Skip).Take(page.PageSize))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new PagedResult<FindingQueueRow>(await WithLocationsAsync(rows, cancellationToken).ConfigureAwait(false), page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<FindingQueueRow>> ExportAsync(FindingQueueFilter filter, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var source = await FilteredAsync(filter, cancellationToken).ConfigureAwait(false);
        var rows = await Rows(Ordered(source, filter.Sort).Take(Math.Clamp(max, 1, 10_000)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return await WithLocationsAsync(rows, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FindingQueueCountRow>> CountOpenAsync(IReadOnlyCollection<string> allowedChecks, CancellationToken cancellationToken)
    {
        var rows = await Visible(allowedChecks)
            .Where(s => s.Finding.Status == FindingStatus.Open)
            .GroupBy(s => new { s.Finding.ModuleCode, s.Finding.SubModuleCode, s.Finding.Severity })
            .Select(g => new { g.Key.ModuleCode, g.Key.SubModuleCode, g.Key.Severity, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(r => new FindingQueueCountRow(r.ModuleCode, r.SubModuleCode, r.Severity, r.Count)).ToList();
    }

    public async Task<(int Mine, int Nobody)> CountAssignmentsAsync(IReadOnlyCollection<string> allowedChecks, Guid userId, CancellationToken cancellationToken)
    {
        var open = Visible(allowedChecks).Where(s => s.Finding.Status == FindingStatus.Open);
        var mine = await open.CountAsync(s => s.Finding.AssigneeId == userId, cancellationToken).ConfigureAwait(false);
        var nobody = await open.CountAsync(s => s.Finding.AssigneeId == null, cancellationToken).ConfigureAwait(false);
        return (mine, nobody);
    }

    public async Task<IReadOnlyList<FindingAssigneeDto>> ListAssigneesAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var people = await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == organizationId
                && u.Status == UserStatus.Active
                && (u.Role == UserRole.OrgAdmin || u.Role == UserRole.Analyst))
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Id)
            .Take(500)
            .Select(u => new { u.Id, u.DisplayName, u.Role })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return people
            .Select(p => new FindingAssigneeDto(p.Id, p.DisplayName, p.Role == UserRole.OrgAdmin ? "Org Admin" : "Analyst"))
            .ToList();
    }

    /// <summary>
    /// Findings of the allowed checks, with the same row rules as the module pages: IP Tracking shows one row per
    /// host (per-address rows are history), Subdomain Mapper lists host names only.
    /// </summary>
    private IQueryable<QueueSource> Visible(IReadOnlyCollection<string> allowedChecks)
    {
        var checks = allowedChecks.ToList();
        return from f in db.Findings.AsNoTracking()
               join a in db.Assets.AsNoTracking() on f.AssetId equals a.Id
               where checks.Contains(f.ModuleCode + "/" + f.SubModuleCode)
                   && (f.SubModuleCode != ScanModules.HistoricIp || f.Key == string.Empty)
                   && (f.SubModuleCode != ScanModules.SubdomainMapper || a.Kind != AssetKind.IpAddress)
               select new QueueSource { Finding = f, Asset = a };
    }

    private async Task<IQueryable<QueueSource>> FilteredAsync(FindingQueueFilter filter, CancellationToken cancellationToken)
    {
        var source = Visible(filter.AllowedChecks);
        if (filter.Ids is { Count: > 0 } selected)
        {
            var ids = selected.ToList();
            source = source.Where(s => ids.Contains(s.Finding.Id));
        }

        if (filter.Module is { } module)
        {
            source = source.Where(s => s.Finding.ModuleCode == module);
        }

        if (filter.SubModule is { } subModule)
        {
            source = source.Where(s => s.Finding.SubModuleCode == subModule);
        }

        if (filter.Severity is { } severity)
        {
            source = source.Where(s => s.Finding.Severity == severity);
        }

        if (filter.Status is { } status)
        {
            source = source.Where(s => s.Finding.Status == status);
        }

        if (filter.OnlyUnassigned)
        {
            source = source.Where(s => s.Finding.AssigneeId == null);
        }
        else if (filter.AssigneeId is { } assignee)
        {
            source = source.Where(s => s.Finding.AssigneeId == assignee);
        }

        if (filter.SeenSince is { } since)
        {
            var from = since.ToUniversalTime();
            source = source.Where(s => s.Finding.LastSeenAt >= from);
        }

        if (filter.Search is { } search)
        {
            var pattern = Like.Contains(search);
            var named = filter.SearchChecks.ToList();
            var located = await db.IpLocations.AsNoTracking()
                .Where(l => !l.Failed
                    && ((l.City != null && EF.Functions.ILike(l.City, pattern, Like.EscapeCharacter))
                        || (l.Country != null && EF.Functions.ILike(l.Country, pattern, Like.EscapeCharacter))))
                .OrderBy(l => l.Ip)
                .Select(l => l.Ip)
                .Take(MaxSearchAddresses)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            source = source.Where(s =>
                EF.Functions.ILike(s.Finding.Reference, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(s.Finding.Title, pattern, Like.EscapeCharacter)
                || (s.Finding.Note != null && EF.Functions.ILike(s.Finding.Note, pattern, Like.EscapeCharacter))
                || EF.Functions.ILike(s.Asset.Value, pattern, Like.EscapeCharacter)
                || named.Contains(s.Finding.ModuleCode + "/" + s.Finding.SubModuleCode)
                || s.Asset.Addresses.Any(ip => located.Contains(ip) || EF.Functions.ILike(ip, pattern, Like.EscapeCharacter)));
        }

        return source;
    }

    private static IQueryable<QueueSource> Ordered(IQueryable<QueueSource> source, string sort) => sort switch
    {
        FindingQueueSort.Newest => source.OrderByDescending(s => s.Finding.FirstSeenAt).ThenBy(s => s.Finding.Id),
        FindingQueueSort.Severity => source.OrderByDescending(s => s.Finding.Severity).ThenByDescending(s => s.Finding.LastSeenAt).ThenBy(s => s.Finding.Id),
        FindingQueueSort.Module => source.OrderBy(s => s.Finding.ModuleCode).ThenBy(s => s.Finding.SubModuleCode)
            .ThenByDescending(s => s.Finding.Severity).ThenBy(s => s.Finding.Id),
        FindingQueueSort.LastSeen => source.OrderByDescending(s => s.Finding.LastSeenAt).ThenBy(s => s.Finding.Id),

        // Risk (FindingRisk): open first, then severity, then most recently seen.
        _ => source.OrderByDescending(s => s.Finding.Status == FindingStatus.Open)
            .ThenByDescending(s => s.Finding.Severity)
            .ThenByDescending(s => s.Finding.LastSeenAt)
            .ThenBy(s => s.Finding.Id),
    };

    private IQueryable<FindingQueueRow> Rows(IQueryable<QueueSource> source) =>
        source.Select(s => new FindingQueueRow(
            s.Finding.Id,
            s.Finding.Reference,
            s.Finding.ModuleCode,
            s.Finding.SubModuleCode,
            s.Finding.Title,
            s.Finding.Note,
            s.Finding.Severity,
            s.Finding.Status,
            s.Asset.Value,
            s.Asset.Addresses,
            s.Finding.FirstSeenAt,
            s.Finding.LastSeenAt,
            s.Finding.AssigneeId,
            s.Finding.AssigneeId == null ? null : db.Users.Where(u => u.Id == s.Finding.AssigneeId).Select(u => u.DisplayName).FirstOrDefault(),
            db.FindingEvents.Count(e => e.FindingId == s.Finding.Id && e.Kind == FindingEventKind.Comment)));

    /// <summary>"City, Country" of each row's first public address, from the IP location cache (one query per page).</summary>
    private async Task<List<FindingQueueRow>> WithLocationsAsync(List<FindingQueueRow> rows, CancellationToken cancellationToken)
    {
        var firstIp = rows.ToDictionary(
            r => r.Id,
            r => r.Addresses.Select(IpGeolocationRefresher.Canonical).FirstOrDefault(ip => ip is not null));
        var ips = firstIp.Values.OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        if (ips.Count == 0)
        {
            return rows;
        }

        var places = await db.IpLocations.AsNoTracking()
            .Where(l => ips.Contains(l.Ip) && !l.Failed)
            .Select(l => new { l.Ip, l.City, l.Country })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var placeByIp = places.ToDictionary(
            p => p.Ip,
            p => string.Join(", ", new[] { p.City, p.Country }.Where(x => !string.IsNullOrWhiteSpace(x))),
            StringComparer.Ordinal);
        return rows
            .Select(r => firstIp[r.Id] is { } ip && placeByIp.TryGetValue(ip, out var place) && place.Length > 0 ? r with { Location = place } : r)
            .ToList();
    }
}
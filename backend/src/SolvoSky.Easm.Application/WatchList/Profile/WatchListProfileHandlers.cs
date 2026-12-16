using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.WatchList.Profile;

// Detail page of one Watch List asset (Overview, Subdomains, IP Addresses, DNS Records, Web Security, Findings,
// History). Read-only; another organisation's identifier is "not found" (404), never 403 (SEC-AZ-05).

/// <summary>Loads the organisation's own identifier (404 otherwise) as row and as scan target.</summary>
public sealed class WatchListAssetLoader(WorkspaceContext context, IWorkspaceQueries workspace)
{
    public async Task<(WatchListItemDto Item, WatchListTarget Target)> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        var item = await workspace.GetWatchListItemAsync(id, cancellationToken) ?? throw new NotFoundException("identifier");
        return (item, new WatchListTarget(item.Id, item.Type, item.Value, item.Status, item.LastScannedAt));
    }
}

public sealed class GetWatchListProfileHandler(WatchListAssetLoader loader, IWatchListProfileQueries profile, IWatchListQueries watchList, IClock clock)
{
    public const int MaxScansRead = 200;

    public async Task<WatchListProfileDto> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (item, target) = await loader.LoadAsync(id, cancellationToken);
        var isName = WatchListFootprint.IsName(target.Type);

        var host = isName || WatchListFootprint.IsAddress(target.Type) ? await profile.GetHostAsync(target.Value, cancellationToken) : null;
        var whois = target.Type == WatchListFootprint.DomainType ? await profile.GetWhoisAsync(target.Value, cancellationToken) : null;
        var webHosts = isName ? await profile.CountWebHostsAsync(target.Value, cancellationToken) : 0;
        var dnsRecords = isName ? await profile.GetDnsRecordsAsync(target.Value, cancellationToken) : null;
        var scans = await profile.ListScansAsync(target.Id, MaxScansRead, cancellationToken);
        var checks = await profile.CountAlertsByCheckAsync(target, cancellationToken);

        WatchListLocation? location = null;
        if (WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is { } ip)
        {
            location = (await watchList.GetLocationsAsync([ip], cancellationToken)).GetValueOrDefault(ip);
        }

        return new WatchListProfileDto(
            item,
            host,
            whois,
            WatchListProfileRules.Dns(host, whois),
            webHosts,
            WatchListProfileRules.ScanHealth(scans, clock.UtcNow),
            checks)
        {
            Location = location,
            DnsRecords = dnsRecords,
        };
    }
}

public sealed class ListWatchListLinkedHostsHandler(WatchListAssetLoader loader, IWatchListProfileQueries profile)
{
    /// <summary>Domains and subdomains on an IP address identifier; other types have none.</summary>
    public async Task<PagedResult<WatchListLinkedHostDto>> HandleAsync(Guid id, WatchListLinkedHostQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        var page = query.ToPageRequest();
        return WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is { } ip
            ? await profile.ListHostsOnAddressAsync(ip, query, cancellationToken)
            : new PagedResult<WatchListLinkedHostDto>([], page.Page, page.PageSize, 0);
    }
}

public sealed class ListWatchListFindingsHandler(WatchListAssetLoader loader, IWatchListProfileQueries profile)
{
    public async Task<PagedResult<WatchListFindingDto>> HandleAsync(Guid id, WatchListFindingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        return await profile.ListFindingsAsync(target, query, cancellationToken);
    }
}

public sealed class GetWatchListHistoryHandler(
    WatchListAssetLoader loader,
    IWatchListProfileQueries profile,
    IWatchListQueries watchList,
    ModuleNames moduleNames)
{
    public async Task<IReadOnlyList<WatchListEventDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (item, target) = await loader.LoadAsync(id, cancellationToken);
        var scans = await profile.ListScansAsync(target.Id, WatchListProfileRules.HistoryScans, cancellationToken);
        IReadOnlyList<WatchListHostRow> hosts = WatchListFootprint.IsName(target.Type)
            ? await watchList.ListHostsAsync([target.Value], includeInactive: true, cancellationToken)
            : [];
        var name = await moduleNames.LoadAsync(cancellationToken);
        return WatchListProfileRules.History(item, scans, hosts, name);
    }
}
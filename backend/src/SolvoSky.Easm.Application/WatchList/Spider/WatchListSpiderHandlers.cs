using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Application.Workspace;

namespace SolvoSky.Easm.Application.WatchList.Spider;

/// <summary>First level of the SpiderMap: the organisation in the token and all of its identifiers.</summary>
public sealed class GetWatchListSpiderHandler(WorkspaceContext context, IWatchListQueries queries)
{
    public async Task<SpiderRootDto> HandleAsync(CancellationToken cancellationToken)
    {
        var organizationId = context.RequireOrganizationId();
        var organization = await queries.GetOrganizationNameAsync(organizationId, cancellationToken) ?? "Organization";
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: false, cancellationToken);
        IReadOnlyList<WatchListAlertRow> alerts = targets.Count == 0 ? [] : await queries.ListOpenAlertsAsync(targets, cancellationToken);
        return WatchListSpider.Root(organization, targets, hosts, alerts);
    }
}

/// <summary>
/// One identifier's branch of the SpiderMap: hosts, their IPs and the networks of those IPs. The identifier must
/// belong to the organisation in the token (404 otherwise).
/// </summary>
public sealed class GetWatchListSpiderBranchHandler(WatchListAssetLoader loader, IWatchListQueries queries)
{
    public async Task<SpiderNode> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        IReadOnlyList<WatchListHostRow> hosts = WatchListFootprint.IsName(target.Type)
            ? await queries.ListHostsAsync([target.Value], includeInactive: false, cancellationToken)
            : [];

        IReadOnlyList<string> ips = WatchListFootprint.IsAddress(target.Type)
            ? new[] { WatchListFootprint.PublicAddress(target.Value) }.OfType<string>().ToList()
            : WatchListSpider.AddressesOf(hosts);
        IReadOnlyDictionary<string, WatchListLocation> locations = ips.Count == 0
            ? new Dictionary<string, WatchListLocation>(StringComparer.Ordinal)
            : await queries.GetLocationsAsync(ips, cancellationToken);
        var alerts = await queries.ListOpenAlertsAsync([target], cancellationToken);
        return WatchListSpider.Branch(target, hosts, alerts, locations);
    }
}
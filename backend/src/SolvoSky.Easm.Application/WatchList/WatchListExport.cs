using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>
/// CSV or PDF of the Watch List: the identifiers (with the list's filters), every subdomain found, or every public
/// IP address found. At most <see cref="ReportExporter.MaxRows"/> rows; values pass the CSV formula guard.
/// </summary>
public sealed class ExportWatchListHandler(WorkspaceContext context, IWatchListQueries queries, ReportExporter exporter)
{
    public async Task<ExportFile> HandleAsync(WatchListExportQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var organizationId = context.RequireOrganizationId();
        var organization = await queries.GetOrganizationNameAsync(organizationId, cancellationToken) ?? "Organization";
        var table = query.View switch
        {
            WatchListExportView.Subdomains => await SubdomainsAsync(organization, query, cancellationToken),
            WatchListExportView.Addresses => await AddressesAsync(organization, query, cancellationToken),
            _ => await IdentifiersAsync(organization, query, cancellationToken),
        };

        var view = query.View.ToString().ToLowerInvariant();
        return exporter.Create(table, query.Format, $"assetscope-{view}-{ReportExporter.Slug(organization)}");
    }

    private async Task<ReportTable> IdentifiersAsync(string organization, WatchListExportQuery query, CancellationToken cancellationToken)
    {
        var items = await queries.ExportIdentifiersAsync(query, ReportExporter.MaxRows, cancellationToken);
        return new ReportTable(
            "Asset Radar – identifiers",
            Details(organization, query.Search),
            ["Type", "Identifier", "Status", "Subdomains found", "IPs found", "Added on (IST)", "Last scanned (IST)"],
            items.Select(i => (IReadOnlyList<string>)
            [
                i.TypeName,
                i.Value,
                i.Status.ToString(),
                Count(i.Subdomains),
                Count(i.Addresses),
                ReportText.IstDateTime(i.SubmittedAt),
                i.LastScannedAt is { } scanned ? ReportText.IstDateTime(scanned) : "Not scanned yet",
            ]).ToList());
    }

    private async Task<ReportTable> SubdomainsAsync(string organization, WatchListExportQuery query, CancellationToken cancellationToken)
    {
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: true, cancellationToken);
        var search = query.Search?.Trim();

        var rows = hosts
            .Where(h => WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .Where(h => string.IsNullOrEmpty(search) || h.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(h => h.RootDomain, StringComparer.Ordinal)
            .ThenBy(h => h.Name, StringComparer.Ordinal)
            .Take(ReportExporter.MaxRows)
            .Select(h => (IReadOnlyList<string>)
            [
                h.Name,
                h.RootDomain,
                StateLabel(h.State),
                string.Join(" ", h.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>()),
                ReportText.IstDateTime(h.FirstSeenAt),
                ReportText.IstDateTime(h.LastSeenAt),
            ])
            .ToList();

        return new ReportTable(
            "Asset Radar – subdomains found",
            Details(organization, search),
            ["Subdomain", "Identifier", "State", "IP addresses", "First seen (IST)", "Last seen (IST)"],
            rows);
    }

    private async Task<ReportTable> AddressesAsync(string organization, WatchListExportQuery query, CancellationToken cancellationToken)
    {
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var groups = await WatchListAddresses.LoadAsync(queries, targets, cancellationToken);
        var shown = WatchListFootprint.Filter(groups, query.Search, "ip").Take(ReportExporter.MaxRows).ToList();
        var locations = await queries.GetLocationsAsync(shown.Select(g => g.Ip).ToList(), cancellationToken);

        return new ReportTable(
            "Asset Radar – IP addresses found",
            Details(organization, query.Search),
            ["IP address", "Version", "Hosts", "Host names", "ASN", "Network", "Location", "Last seen (IST)"],
            shown.Select(g =>
            {
                var location = locations.GetValueOrDefault(g.Ip);
                return (IReadOnlyList<string>)
                [
                    g.Ip,
                    g.Version,
                    ReportText.Number(g.Hosts.Count),
                    HostNames(g.Hosts),
                    location?.Asn ?? string.Empty,
                    location?.Network ?? string.Empty,
                    string.Join(", ", new[] { location?.City, location?.Country }.Where(p => !string.IsNullOrWhiteSpace(p))),
                    g.LastSeenAt is { } seen ? ReportText.IstDateTime(seen) : string.Empty,
                ];
            }).ToList());
    }

    private static IReadOnlyList<string> Details(string organization, string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? [$"Organization: {organization}"]
            : [$"Organization: {organization}", $"Search: {search.Trim()}"];

    private static string Count(int? value) => value is { } n ? ReportText.Number(n) : "—";

    internal static string StateLabel(AssetState state) => state switch
    {
        AssetState.New => "New",
        AssetState.Inactive => "Inactive",
        _ => "Active",
    };

    internal static string HostNames(IReadOnlyList<string> hosts) =>
        hosts.Count <= WatchListFootprint.MaxHostsListed
            ? string.Join(" ", hosts)
            : $"{string.Join(" ", hosts.Take(WatchListFootprint.MaxHostsListed))} (+{ReportText.Number(hosts.Count - WatchListFootprint.MaxHostsListed)} more)";
}
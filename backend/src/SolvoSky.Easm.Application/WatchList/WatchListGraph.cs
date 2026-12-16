using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>A node found under an identifier on the attack-surface map: a subdomain, an IP or a linked host.</summary>
public sealed record WatchListGraphChild(string Name, string Kind, AssetState? State, WatchListAlertCounts Alerts);

/// <summary>One identifier on the attack-surface map with the busiest things found under it.</summary>
public sealed record WatchListGraphNode(
    Guid Id,
    string Type,
    string Value,
    VerificationStatus Status,
    WatchListAlertCounts Alerts,
    int Subdomains,
    int Addresses,
    IReadOnlyList<WatchListGraphChild> Children,
    int ChildrenTotal);

public sealed record WatchListGraphDto(IReadOnlyList<WatchListGraphNode> Identifiers, int IdentifiersTotal);

/// <summary>
/// Attack-surface map of the AssetScope page (pure, unit-tested): identifiers with the most open alerts first, and
/// under each the subdomains and public IPs found (riskiest first). Capped so the map stays readable.
/// </summary>
public static class WatchListGraph
{
    public const int MaxIdentifiers = 12;
    public const int MaxChildren = 16;

    public static WatchListGraphDto Build(
        IReadOnlyList<WatchListTarget> targets,
        IReadOnlyList<WatchListHostRow> hosts,
        IReadOnlyList<WatchListAlertRow> alerts)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(alerts);

        var live = hosts.Where(h => WatchListFootprint.IsLive(h.State)).ToList();
        var byRoot = live.ToLookup(h => h.RootDomain, StringComparer.Ordinal);
        var alertsByValue = alerts.ToLookup(a => a.Value, StringComparer.Ordinal);

        var nodes = targets
            .Select(t => Node(t, byRoot[t.Value].ToList(), live, alerts, alertsByValue))
            .OrderByDescending(n => Rank(n.Alerts))
            .ThenByDescending(n => n.ChildrenTotal)
            .ThenBy(n => n.Value, StringComparer.Ordinal)
            .Take(MaxIdentifiers)
            .ToList();
        return new WatchListGraphDto(nodes, targets.Count);
    }

    /// <summary>Weight used to put the riskiest first (one critical outranks any number of lows below 1,000).</summary>
    public static long Rank(WatchListAlertCounts a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return (a.Critical * 1_000_000_000L) + (a.High * 1_000_000L) + (a.Medium * 1_000L) + a.Low;
    }

    private static WatchListGraphNode Node(
        WatchListTarget target,
        List<WatchListHostRow> own,
        List<WatchListHostRow> live,
        IReadOnlyList<WatchListAlertRow> alerts,
        ILookup<string, WatchListAlertRow> alertsByValue)
    {
        var children = new List<WatchListGraphChild>();
        if (WatchListFootprint.IsName(target.Type))
        {
            children.AddRange(own
                .Where(h => WatchListFootprint.IsSubdomainOf(h, target.Value))
                .DistinctBy(h => h.Name, StringComparer.Ordinal)
                .Select(h => new WatchListGraphChild(h.Name, "subdomain", h.State, Count(alertsByValue[h.Name]))));
            children.AddRange(WatchListFootprint.Group(own)
                .Select(g => new WatchListGraphChild(g.Ip, "ip", null, Count(alertsByValue[g.Ip]))));
        }
        else if (WatchListFootprint.IsAddress(target.Type) && WatchListFootprint.PublicAddress(target.Value) is { } ip)
        {
            children.AddRange(live
                .Where(h => h.Addresses.Contains(ip, StringComparer.Ordinal))
                .DistinctBy(h => h.Name, StringComparer.Ordinal)
                .Select(h => new WatchListGraphChild(h.Name, "host", h.State, Count(alertsByValue[h.Name]))));
        }

        var counts = WatchListFootprint.CountsFor(target, own);
        var shown = children
            .OrderByDescending(c => Rank(c.Alerts))
            .ThenBy(c => c.Kind == "ip" ? 1 : 0)
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .Take(MaxChildren)
            .ToList();

        return new WatchListGraphNode(
            target.Id,
            target.Type,
            target.Value,
            target.Status,
            WatchListInsights.AlertsFor(target, alerts),
            counts.Subdomains ?? 0,
            counts.Addresses ?? 0,
            shown,
            children.Count);
    }

    private static WatchListAlertCounts Count(IEnumerable<WatchListAlertRow> rows) =>
        WatchListAlertCounts.From(rows.DistinctBy(r => r.FindingId).Select(r => r.Severity));
}

public sealed class GetWatchListGraphHandler(WorkspaceContext context, IWatchListQueries queries)
{
    public async Task<WatchListGraphDto> HandleAsync(CancellationToken cancellationToken)
    {
        context.RequireOrganizationId();
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: false, cancellationToken);
        IReadOnlyList<WatchListAlertRow> alerts = targets.Count == 0 ? [] : await queries.ListOpenAlertsAsync(targets, cancellationToken);
        return WatchListGraph.Build(targets, hosts, alerts);
    }
}
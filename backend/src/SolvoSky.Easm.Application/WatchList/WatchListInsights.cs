using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>
/// An alert (finding) and the asset it is on, for counting alerts per AssetScope identifier. <see cref="ClosedAt"/> is
/// null while the alert is open; closed alerts are only read for the day-by-day trend.
/// </summary>
public sealed record WatchListAlertRow(
    Guid FindingId,
    FindingSeverity Severity,
    Guid? IdentifierId,
    string RootDomain,
    AssetKind Kind,
    string Value,
    DateTimeOffset? FirstSeenAt = null,
    DateTimeOffset? ClosedAt = null);

/// <summary>Open alerts by severity (the four platform levels).</summary>
public sealed record WatchListAlertCounts(int Critical, int High, int Medium, int Low)
{
    public static readonly WatchListAlertCounts None = new(0, 0, 0, 0);

    public int Total => Critical + High + Medium + Low;

    public static WatchListAlertCounts From(IEnumerable<FindingSeverity> severities)
    {
        ArgumentNullException.ThrowIfNull(severities);
        var list = severities.ToList();
        return new WatchListAlertCounts(
            list.Count(s => s == FindingSeverity.Critical),
            list.Count(s => s == FindingSeverity.High),
            list.Count(s => s == FindingSeverity.Medium),
            list.Count(s => s == FindingSeverity.Low));
    }
}

public sealed record WatchListTrendPoint(DateOnly Date, int Subdomains);

public sealed record WatchListCount(string Name, int Count);

/// <summary>
/// Dashboard numbers of the Watch List, worked out from stored data (pure functions, unit-tested): open alerts per
/// identifier, subdomains discovered per day, and the networks and countries the public addresses are in.
/// </summary>
public static class WatchListInsights
{
    public const int TrendDays = 30;
    public const int TopCount = 6;

    /// <summary>
    /// An alert belongs to an identifier when its asset was found under it (its identifier, its registered root
    /// domain) or, for an IP address identifier, is that address.
    /// </summary>
    public static bool BelongsTo(WatchListAlertRow row, WatchListTarget target)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(target);
        if (row.IdentifierId == target.Id)
        {
            return true;
        }

        if (WatchListFootprint.IsName(target.Type))
        {
            return string.Equals(row.RootDomain, target.Value, StringComparison.Ordinal);
        }

        return WatchListFootprint.IsAddress(target.Type)
            && row.Kind == AssetKind.IpAddress
            && string.Equals(row.Value, target.Value, StringComparison.Ordinal);
    }

    public static WatchListAlertCounts AlertsFor(WatchListTarget target, IEnumerable<WatchListAlertRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return WatchListAlertCounts.From(rows.Where(r => BelongsTo(r, target)).DistinctBy(r => r.FindingId).Select(r => r.Severity));
    }

    /// <summary>Open alerts on any watched identifier, each alert counted once.</summary>
    public static WatchListAlertCounts AlertsForAll(IReadOnlyList<WatchListTarget> targets, IEnumerable<WatchListAlertRow> rows)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(rows);
        return WatchListAlertCounts.From(rows.Where(r => targets.Any(t => BelongsTo(r, t))).DistinctBy(r => r.FindingId).Select(r => r.Severity));
    }

    /// <summary>Subdomains first found on each India day of the last <see cref="TrendDays"/> days (zeros included).</summary>
    public static IReadOnlyList<WatchListTrendPoint> Discovery(IEnumerable<WatchListHostRow> hosts, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        var first = today.AddDays(-(TrendDays - 1));
        var perDay = hosts
            .Where(h => WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .DistinctBy(h => h.Name, StringComparer.Ordinal)
            .Select(h => DateOnly.FromDateTime(h.FirstSeenAt.ToOffset(IstCalendar.Offset).DateTime))
            .Where(d => d >= first && d <= today)
            .GroupBy(d => d)
            .ToDictionary(g => g.Key, g => g.Count());

        return Enumerable.Range(0, TrendDays)
            .Select(i => first.AddDays(i))
            .Select(d => new WatchListTrendPoint(d, perDay.GetValueOrDefault(d)))
            .ToList();
    }

    /// <summary>The networks (owner, else ASN) and countries with the most addresses; unknown ones are left out.</summary>
    public static (IReadOnlyList<WatchListCount> Networks, IReadOnlyList<WatchListCount> Countries) Locations(
        IReadOnlyCollection<string> ips,
        IReadOnlyDictionary<string, WatchListLocation> locations)
    {
        ArgumentNullException.ThrowIfNull(ips);
        ArgumentNullException.ThrowIfNull(locations);
        var known = ips.Select(ip => locations.GetValueOrDefault(ip)).OfType<WatchListLocation>().ToList();
        return (Top(known.Select(l => Clean(l.Network) ?? Clean(l.Asn))), Top(known.Select(l => Clean(l.Country))));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<WatchListCount> Top(IEnumerable<string?> names) =>
        names.OfType<string>()
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Select(g => new WatchListCount(g.First(), g.Count()))
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Take(TopCount)
            .ToList();
}
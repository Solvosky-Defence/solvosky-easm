using FluentValidation;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>Day-by-day totals behind the AssetScope cards (one value per India day, oldest first).</summary>
public sealed record WatchListTrendsDto(
    IReadOnlyList<DateOnly> Days,
    IReadOnlyList<int> Assets,
    IReadOnlyList<int> Verified,
    IReadOnlyDictionary<string, IReadOnlyList<int>> Groups,
    IReadOnlyList<int> Subdomains,
    IReadOnlyList<int> Addresses,
    IReadOnlyList<int> OpenAlerts,
    IReadOnlyList<int> UrgentAlerts,
    IReadOnlyList<int> NewSubdomains);

public sealed class WatchListTrendsQuery
{
    public static readonly int[] AllowedDays = [7, 30, 90];

    public int Days { get; init; } = 30;
}

public sealed class WatchListTrendsQueryValidator : AbstractValidator<WatchListTrendsQuery>
{
    public WatchListTrendsQueryValidator()
    {
        RuleFor(x => x.Days).Must(d => WatchListTrendsQuery.AllowedDays.Contains(d)).WithMessage("Choose 7, 30 or 90 days.");
    }
}

/// <summary>
/// Totals as they stood at the end of each India day (pure, unit-tested). Identifiers count from when they were added
/// (and verified). Subdomains and public IPs count from when they were first found until they went inactive (after
/// their last sighting). Alerts count from when they were first seen until they were closed (fixed, accepted, false
/// positive or auto-resolved), so the chart shows how many were really open on each day, not only today's.
/// </summary>
public static class WatchListTrends
{
    public static WatchListTrendsDto Build(
        IReadOnlyList<WatchListTarget> targets,
        IReadOnlyList<WatchListHostRow> hosts,
        IReadOnlyList<WatchListAlertRow> alerts,
        DateOnly today,
        int days)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(alerts);
        var range = Enumerable.Range(0, days).Select(i => today.AddDays(i - days + 1)).ToList();

        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).ToHashSet(StringComparer.Ordinal);
        var own = hosts.Where(h => roots.Contains(h.RootDomain)).ToList();

        var subdomains = own
            .Where(h => WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .GroupBy(h => h.Name, StringComparer.Ordinal)
            .Select(g => Lifetime(g, today))
            .ToList();

        var addresses = new Dictionary<string, (DateOnly Start, DateOnly? End)>(StringComparer.Ordinal);
        foreach (var host in own)
        {
            var life = Lifetime([host], today);
            foreach (var ip in host.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>())
            {
                addresses[ip] = addresses.TryGetValue(ip, out var seen) ? Merge(seen, life) : life;
            }
        }

        foreach (var target in targets.Where(t => WatchListFootprint.IsAddress(t.Type)))
        {
            if (WatchListFootprint.PublicAddress(target.Value) is { } ip && target.AddedAt is { } added)
            {
                var life = (Day(added), (DateOnly?)null);
                addresses[ip] = addresses.TryGetValue(ip, out var seen) ? Merge(seen, life) : life;
            }
        }

        var raised = alerts.DistinctBy(a => a.FindingId).ToList();
        var urgent = raised.Where(a => a.Severity >= FindingSeverity.High).ToList();
        var groups = WatchListGroups.All.ToDictionary(
            g => g.Key,
            g => Running(range, targets.Where(t => g.Types.Contains(t.Type)).Select(t => Day(t.AddedAt))),
            StringComparer.Ordinal);

        return new WatchListTrendsDto(
            range,
            Running(range, targets.Select(t => Day(t.AddedAt))),
            Running(range, targets.Where(t => t.Status == VerificationStatus.Verified).Select(t => Day(t.VerifiedAt ?? t.AddedAt))),
            groups,
            Alive(range, subdomains),
            Alive(range, addresses.Values),
            Alive(range, raised.Select(AlertLifetime)),
            Alive(range, urgent.Select(AlertLifetime)),
            Daily(range, subdomains.Select(s => s.Start)));
    }

    /// <summary>
    /// Alerts behind the alert trend: all open ones, plus the ones closed since the first day of the range (an alert
    /// closed before the range adds nothing to any day in it).
    /// </summary>
    public static async Task<IReadOnlyList<WatchListAlertRow>> LoadAlertsAsync(
        IWatchListQueries queries,
        IReadOnlyList<WatchListTarget> targets,
        DateOnly today,
        int days,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Count == 0)
        {
            return [];
        }

        // Midnight India time on the first day of the range, as UTC (the database stores and compares UTC only).
        var since = new DateTimeOffset(today.AddDays(1 - days).ToDateTime(TimeOnly.MinValue), IstCalendar.Offset).ToUniversalTime();
        var open = await queries.ListOpenAlertsAsync(targets, cancellationToken).ConfigureAwait(false);
        var closed = await queries.ListClosedAlertsAsync(targets, since, cancellationToken).ConfigureAwait(false);
        return [.. open, .. closed];
    }

    /// <summary>For each day, how many of the given start days are exactly that day.</summary>
    public static IReadOnlyList<int> Daily(IReadOnlyList<DateOnly> range, IEnumerable<DateOnly> starts)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(starts);
        var perDay = starts.GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());
        return range.Select(d => perDay.GetValueOrDefault(d)).ToList();
    }

    /// <summary>For each day, how many of the given start days are on or before it.</summary>
    public static IReadOnlyList<int> Running(IReadOnlyList<DateOnly> range, IEnumerable<DateOnly> starts)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(starts);
        var sorted = starts.Order().ToList();
        var result = new List<int>(range.Count);
        var index = 0;
        foreach (var day in range)
        {
            while (index < sorted.Count && sorted[index] <= day)
            {
                index++;
            }

            result.Add(index);
        }

        return result;
    }

    /// <summary>For each day, how many items had started on or before it and not yet ended (end day excluded).</summary>
    public static IReadOnlyList<int> Alive(IReadOnlyList<DateOnly> range, IEnumerable<(DateOnly Start, DateOnly? End)> lifetimes)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(lifetimes);
        var list = lifetimes.ToList();
        var started = Running(range, list.Select(l => l.Start));
        var ended = Running(range, list.Where(l => l.End is not null).Select(l => l.End!.Value));
        return started.Zip(ended, (s, e) => s - e).ToList();
    }

    /// <summary>
    /// A host is present from its first sighting. Once every row of it is inactive it is gone from the day after its
    /// last sighting, and gone by today at the latest (so today's value matches the live counts on the cards).
    /// </summary>
    private static (DateOnly Start, DateOnly? End) Lifetime(IEnumerable<WatchListHostRow> rows, DateOnly today)
    {
        var list = rows.ToList();
        var start = Day(list.Min(h => h.FirstSeenAt));
        if (list.Exists(h => WatchListFootprint.IsLive(h.State)))
        {
            return (start, null);
        }

        var gone = Day(list.Max(h => h.LastSeenAt)).AddDays(1);
        return (start, gone > today ? today : gone);
    }

    /// <summary>An IP seen on several hosts: present from the earliest start until the last of them goes.</summary>
    private static (DateOnly Start, DateOnly? End) Merge((DateOnly Start, DateOnly? End) a, (DateOnly Start, DateOnly? End) b) =>
        (a.Start < b.Start ? a.Start : b.Start, a.End is null || b.End is null ? null : (a.End > b.End ? a.End : b.End));

    /// <summary>An alert is open from the day it was first seen until the day it was closed (if it was).</summary>
    private static (DateOnly Start, DateOnly? End) AlertLifetime(WatchListAlertRow alert) =>
        (Day(alert.FirstSeenAt), alert.ClosedAt is { } closed ? Day(closed) : null);

    /// <summary>India day of a moment; unknown moments count from the start of time (always included).</summary>
    private static DateOnly Day(DateTimeOffset? at) =>
        at is { } value ? DateOnly.FromDateTime(value.ToOffset(IstCalendar.Offset).DateTime) : DateOnly.MinValue;
}

public sealed class GetWatchListTrendsHandler(WorkspaceContext context, IWatchListQueries queries, IClock clock)
{
    public async Task<WatchListTrendsDto> HandleAsync(WatchListTrendsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        context.RequireOrganizationId();
        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: true, cancellationToken);
        var today = IstCalendar.Today(clock);
        var alerts = await WatchListTrends.LoadAlertsAsync(queries, targets, today, query.Days, cancellationToken);
        return WatchListTrends.Build(targets, hosts, alerts, today, query.Days);
    }
}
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
/// Running totals as they stood at the end of each India day (pure, unit-tested): identifiers by when they were
/// added (and verified), subdomains and public IPs by when they were first found (live ones), and today's open
/// alerts by when they were first seen. Everything still present today is counted from its first day.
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
        var live = hosts.Where(h => roots.Contains(h.RootDomain) && WatchListFootprint.IsLive(h.State)).ToList();

        var subdomains = live
            .Where(h => WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .GroupBy(h => h.Name, StringComparer.Ordinal)
            .Select(g => Day(g.Min(h => h.FirstSeenAt)))
            .ToList();

        var addressDays = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        foreach (var host in live)
        {
            foreach (var ip in host.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>())
            {
                var day = Day(host.FirstSeenAt);
                addressDays[ip] = addressDays.TryGetValue(ip, out var seen) && seen < day ? seen : day;
            }
        }

        foreach (var target in targets.Where(t => WatchListFootprint.IsAddress(t.Type)))
        {
            if (WatchListFootprint.PublicAddress(target.Value) is { } ip && target.AddedAt is { } added)
            {
                var day = Day(added);
                addressDays[ip] = addressDays.TryGetValue(ip, out var seen) && seen < day ? seen : day;
            }
        }

        var open = alerts.DistinctBy(a => a.FindingId).ToList();
        var groups = WatchListGroups.All.ToDictionary(
            g => g.Key,
            g => Running(range, targets.Where(t => g.Types.Contains(t.Type)).Select(t => Day(t.AddedAt))),
            StringComparer.Ordinal);

        return new WatchListTrendsDto(
            range,
            Running(range, targets.Select(t => Day(t.AddedAt))),
            Running(range, targets.Where(t => t.Status == VerificationStatus.Verified).Select(t => Day(t.VerifiedAt ?? t.AddedAt))),
            groups,
            Running(range, subdomains),
            Running(range, addressDays.Values),
            Running(range, open.Select(a => Day(a.FirstSeenAt))),
            Running(range, open.Where(a => a.Severity >= FindingSeverity.High).Select(a => Day(a.FirstSeenAt))),
            Daily(range, subdomains));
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
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: false, cancellationToken);
        IReadOnlyList<WatchListAlertRow> alerts = targets.Count == 0 ? [] : await queries.ListOpenAlertsAsync(targets, cancellationToken);
        return WatchListTrends.Build(targets, hosts, alerts, IstCalendar.Today(clock), query.Days);
    }
}
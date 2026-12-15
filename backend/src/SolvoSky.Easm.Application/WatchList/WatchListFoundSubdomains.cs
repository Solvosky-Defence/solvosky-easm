using FluentValidation;

using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList;

/// <summary>
/// A subdomain on the Watch List "Subdomains" tab: found by the scans under a domain or subdomain identifier, or added
/// as a subdomain identifier itself (<see cref="AddedAsIdentifier"/>). <see cref="Domain"/> is the main domain it is under.
/// </summary>
public sealed record WatchListFoundSubdomainDto(
    string Name,
    string? Domain,
    AssetState? State,
    IReadOnlyList<string> Addresses,
    DateTimeOffset? FirstSeenAt,
    DateTimeOffset? LastSeenAt,
    bool AddedAsIdentifier);

/// <summary>Every subdomain of the organisation (all main domains), newest state first per name.</summary>
public sealed class WatchListFoundSubdomainQuery : PagedQuery
{
    public static readonly string[] SortFields = ["name", "domain", "state", "firstSeen", "lastSeen"];

    public AssetState? State { get; init; }
}

public sealed class WatchListFoundSubdomainQueryValidator : PagedQueryValidator<WatchListFoundSubdomainQuery>
{
    public WatchListFoundSubdomainQueryValidator()
    {
        RuleFor(x => x.State).IsInEnum();
    }
}

/// <summary>Builds, filters and sorts the "Subdomains" tab rows (pure functions, unit-tested).</summary>
public static class WatchListFoundSubdomains
{
    public static IReadOnlyList<WatchListFoundSubdomainDto> Build(IReadOnlyList<WatchListTarget> targets, IReadOnlyList<WatchListHostRow> hosts)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(hosts);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).ToHashSet(StringComparer.Ordinal);
        var added = targets.Where(t => t.Type == WatchListFootprint.SubdomainType).Select(t => t.Value).ToHashSet(StringComparer.Ordinal);

        var found = hosts
            .Where(h => roots.Contains(h.RootDomain) && WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .GroupBy(h => h.Name, StringComparer.Ordinal)
            .Select(g => g.OrderBy(h => h.State == AssetState.Inactive ? 1 : 0).First())
            .Select(h => new WatchListFoundSubdomainDto(
                h.Name,
                h.RootDomain,
                h.State,
                h.Addresses.Select(WatchListFootprint.PublicAddress).OfType<string>().Distinct(StringComparer.Ordinal).ToList(),
                h.FirstSeenAt,
                h.LastSeenAt,
                added.Contains(h.Name)))
            .ToList();

        var foundNames = found.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var domains = targets.Where(t => t.Type == WatchListFootprint.DomainType).Select(t => t.Value).ToList();
        found.AddRange(added
            .Where(name => !foundNames.Contains(name))
            .Select(name => new WatchListFoundSubdomainDto(name, ParentOf(name, domains), null, [], null, null, AddedAsIdentifier: true)));
        return found;
    }

    /// <summary>The longest domain identifier the name is under (a.b.bank.in → bank.in), or null.</summary>
    public static string? ParentOf(string name, IEnumerable<string> domains)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(domains);
        return domains
            .Where(d => name.EndsWith("." + d, StringComparison.Ordinal))
            .OrderByDescending(d => d.Length)
            .FirstOrDefault();
    }

    /// <summary>Search (subdomain or main domain), state filter and sort; <paramref name="sort"/> is already validated.</summary>
    public static IReadOnlyList<WatchListFoundSubdomainDto> Filter(IEnumerable<WatchListFoundSubdomainDto> rows, WatchListFoundSubdomainQuery query, SortSpec sort)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(sort);
        var text = query.Search?.Trim();
        var matching = rows
            .Where(r => query.State is not { } state || r.State == state)
            .Where(r => string.IsNullOrEmpty(text)
                || r.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (r.Domain?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false));

        var first = sort.Fields[0];
        Func<WatchListFoundSubdomainDto, object?> key = first.Field switch
        {
            "domain" => r => r.Domain ?? string.Empty,
            "state" => r => r.State?.ToString() ?? string.Empty,
            "firstSeen" => r => r.FirstSeenAt ?? DateTimeOffset.MinValue,
            "lastSeen" => r => r.LastSeenAt ?? DateTimeOffset.MinValue,
            _ => r => r.Name,
        };

        var ordered = first.Descending ? matching.OrderByDescending(key, Comparer<object?>.Default) : matching.OrderBy(key, Comparer<object?>.Default);
        return ordered.ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
    }
}

public sealed class ListWatchListFoundSubdomainsHandler(Workspace.WorkspaceContext context, IWatchListQueries queries)
{
    public async Task<PagedResult<WatchListFoundSubdomainDto>> HandleAsync(WatchListFoundSubdomainQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        context.RequireOrganizationId();
        var sort = SortSpec.Parse(query.Sort, WatchListFoundSubdomainQuery.SortFields, "name", tieBreaker: "name"); // 400 on unknown fields

        var targets = await queries.ListTargetsAsync(WatchListLimits.MaxTargets, cancellationToken);
        var roots = targets.Where(t => WatchListFootprint.IsName(t.Type)).Select(t => t.Value).Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyList<WatchListHostRow> hosts = roots.Count == 0 ? [] : await queries.ListHostsAsync(roots, includeInactive: true, cancellationToken);

        var rows = WatchListFoundSubdomains.Filter(WatchListFoundSubdomains.Build(targets, hosts), query, sort);
        var page = query.ToPageRequest();
        return new PagedResult<WatchListFoundSubdomainDto>(rows.Skip(page.Skip).Take(page.PageSize).ToList(), page.Page, page.PageSize, rows.Count);
    }
}
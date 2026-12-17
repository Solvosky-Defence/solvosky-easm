using SolvoSky.Easm.Application.Common.Exceptions;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary>Turns the validated query string into a <see cref="FindingQueueFilter"/> (pure, unit-tested).</summary>
public static class FindingQueueFilters
{
    public static FindingQueueFilter Build(FindingQueueQuery query, FindingQueueCatalog catalog, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(catalog);

        Guid? assignee = null;
        var unassigned = false;
        switch (query.Assignee)
        {
            case null:
                break;
            case FindingQueueQuery.AssignedToMe:
                assignee = userId;
                break;
            case FindingQueueQuery.Unassigned:
                unassigned = true;
                break;
            default:
                assignee = Guid.TryParse(query.Assignee, out var id) && id != Guid.Empty
                    ? id
                    : throw new BusinessRuleException("invalid_assignee", "Unknown assignee", "Assignee must be \"me\", \"none\" or a user ID.");
                break;
        }

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return new FindingQueueFilter(
            catalog.AllowedChecks,
            Clean(query.Module),
            Clean(query.SubModule),
            query.Severity,
            query.Status,
            assignee,
            unassigned,
            query.Days is { } days ? now.AddDays(-days) : null,
            search,
            catalog.ChecksNamed(search),
            query.Sort ?? FindingQueueSort.Risk,
            query.Ids is { Length: > 0 } ids ? ids.Distinct().ToList() : null);
    }

    private static string? Clean(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToLowerInvariant();
}
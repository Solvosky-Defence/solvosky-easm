using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Paging;

namespace SolvoSky.Easm.Infrastructure.Persistence.Querying;

/// <summary>
/// Server-side sorting and offset paging for EF Core queries (docs/foundation/14).
/// Rules: always filter by organisation first (tenant filter), project to DTOs with Select, then sort, then page.
/// Keyset (cursor) paging for very large tables (findings, assets) is added with those tables in Phase F,
/// using <see cref="CursorCodec"/> for the cursor format.
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Applies an allow-listed <see cref="SortSpec"/>. <paramref name="sortMap"/> maps each allowed field
    /// (and the tie-breaker, usually <c>id</c>) to a column expression; use a case-insensitive dictionary.
    /// </summary>
    public static IOrderedQueryable<T> ApplySort<T>(
        this IQueryable<T> source,
        SortSpec sort,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>> sortMap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sort);
        ArgumentNullException.ThrowIfNull(sortMap);

        IOrderedQueryable<T>? ordered = null;

        foreach (var field in sort.Fields)
        {
            if (!sortMap.TryGetValue(field.Field, out var keySelector))
            {
                throw new InvalidOperationException($"No sort mapping is defined for field '{field.Field}'.");
            }

            ordered = ordered is null
                ? field.Descending ? source.OrderByDescending(keySelector) : source.OrderBy(keySelector)
                : field.Descending ? ordered.ThenByDescending(keySelector) : ordered.ThenBy(keySelector);
        }

        return ordered ?? throw new InvalidOperationException("The sort specification is empty.");
    }

    /// <summary>Runs <c>COUNT(*)</c> and one page query. The query must already be sorted.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IOrderedQueryable<T> query,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);

        var totalCount = await query.LongCountAsync(cancellationToken).ConfigureAwait(false);

        List<T> items = totalCount <= page.Skip
            ? []
            : await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);

        return new PagedResult<T>(items, page.Page, page.PageSize, totalCount);
    }
}
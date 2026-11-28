namespace SolvoSky.Easm.Application.Common.Paging;

/// <summary>Validated offset paging request (docs/foundation/14-pagination-filtering-sorting.md).</summary>
public sealed record PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxPage = 100_000;

    public PageRequest(int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, MaxPage);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, MaxPageSize);

        Page = page;
        PageSize = pageSize;
    }

    public int Page { get; }

    public int PageSize { get; }

    public int Skip => (Page - 1) * PageSize;
}

/// <summary>Offset paging response: <c>{ items, page, pageSize, totalCount, totalPages }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount)
{
    public int TotalPages => TotalCount == 0
        ? 0
        : (int)Math.Min(int.MaxValue, (TotalCount + PageSize - 1) / PageSize);
}

/// <summary>Keyset (cursor) paging response: <c>{ items, nextCursor, hasMore }</c>.</summary>
public sealed record CursorResult<T>(IReadOnlyList<T> Items, string? NextCursor, bool HasMore);

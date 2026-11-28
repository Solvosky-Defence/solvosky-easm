using FluentValidation;
using SolvoSky.Easm.Application.Common.Validation;

namespace SolvoSky.Easm.Application.Common.Paging;

/// <summary>
/// Base class for list queries bound from the query string:
/// <c>?page=2&amp;pageSize=25&amp;sort=-lastSeen,name&amp;search=api</c>.
/// Each list endpoint derives its own query (adding its filters) and validator.
/// </summary>
public abstract class PagedQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PageRequest.DefaultPageSize;

    public string? Sort { get; init; }

    public string? Search { get; init; }

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

/// <summary>
/// Shared rules for every list query. Derive: <c>public sealed class XQueryValidator : PagedQueryValidator&lt;XQuery&gt;</c>.
/// </summary>
public abstract class PagedQueryValidator<T> : AbstractValidator<T>
    where T : PagedQuery
{
    public const int MaxSearchLength = 100;

    protected PagedQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, PageRequest.MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
        RuleFor(x => x.Sort)
            .Must(sort => sort is null || sort.Length <= SortSpec.MaxLength)
            .WithMessage($"Sort must be at most {SortSpec.MaxLength} characters.");
        RuleFor(x => x.Search).SafeText(MaxSearchLength);
    }
}

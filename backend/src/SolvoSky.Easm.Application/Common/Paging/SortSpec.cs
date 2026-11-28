using FluentValidation;
using FluentValidation.Results;

namespace SolvoSky.Easm.Application.Common.Paging;

public sealed record SortField(string Field, bool Descending);

/// <summary>
/// Parsed, allow-listed sort specification. Syntax: <c>sort=-lastSeen,name</c> (<c>-</c> = descending).
/// Only fields in the endpoint's allow-list are accepted; a tie-breaker (default <c>id</c>) is always appended
/// so that paging is stable.
/// </summary>
public sealed class SortSpec
{
    public const int MaxLength = 200;
    public const int MaxFields = 3;

    private SortSpec(IReadOnlyList<SortField> fields) => Fields = fields;

    public IReadOnlyList<SortField> Fields { get; }

    /// <exception cref="ValidationException">When the sort string is invalid (reported on field <c>sort</c>).</exception>
    public static SortSpec Parse(
        string? sort,
        IReadOnlyCollection<string> allowedFields,
        string defaultSort,
        string tieBreaker = "id")
    {
        ArgumentNullException.ThrowIfNull(allowedFields);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultSort);
        ArgumentException.ThrowIfNullOrWhiteSpace(tieBreaker);

        var input = string.IsNullOrWhiteSpace(sort) ? defaultSort : sort;
        if (input.Length > MaxLength)
        {
            throw Invalid($"Sort must be at most {MaxLength} characters.");
        }

        var parts = input.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Length > MaxFields)
        {
            throw Invalid($"Sort by 1 to {MaxFields} fields.");
        }

        var fields = new List<SortField>(parts.Length + 1);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in parts)
        {
            var descending = part.StartsWith('-');
            var name = descending ? part[1..] : part.TrimStart('+');

            // Do not echo the requested name back (foundation 07): list the allowed fields instead.
            var canonical = allowedFields.FirstOrDefault(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase))
                ?? throw Invalid($"Sorting by this field is not allowed. Allowed fields: {string.Join(", ", allowedFields)}.");

            if (!seen.Add(canonical))
            {
                throw Invalid("Each sort field may be used only once.");
            }

            fields.Add(new SortField(canonical, descending));
        }

        if (!seen.Contains(tieBreaker))
        {
            fields.Add(new SortField(tieBreaker, fields[^1].Descending));
        }

        return new SortSpec(fields);
    }

    private static ValidationException Invalid(string message) =>
        new([new ValidationFailure("sort", message)]);
}

using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>A column filter of a module table: rows whose <see cref="Key"/> column shows <see cref="Value"/>.</summary>
public sealed record ColumnFilter(string Key, string Value);

/// <summary>
/// Search and column filters of the module tables, applied to the values the table SHOWS (the same data the row's
/// columns are made of), so every visible value can be searched and filtered: Alert ID, asset, IPs, ports, services,
/// technologies, locations, issuers, check results … Only text is compared; nothing is evaluated.
/// </summary>
public static partial class FindingSearch
{
    public const int MaxFilters = 8;
    public const int MaxValueLength = 200;
    public const int MaxOptionKeys = 20;
    public const int MaxOptionsPerKey = 50;

    private const int MaxOptionLength = 120;

    /// <summary>Column keys: a letter, then letters or digits (catalog keys like "ipVersion", "mtaSts").</summary>
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]{0,39}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();

    public static bool IsKey(string? key) => key is not null && KeyRegex().IsMatch(key);

    /// <summary>"key:value" from the query string; anything malformed is rejected by the validator before this runs.</summary>
    public static bool TryParse(string? text, out ColumnFilter filter)
    {
        filter = new ColumnFilter(string.Empty, string.Empty);
        var colon = text?.IndexOf(':', StringComparison.Ordinal) ?? -1;
        if (text is null || colon <= 0)
        {
            return false;
        }

        var key = text[..colon];
        var value = text[(colon + 1)..].Trim();
        if (!IsKey(key) || value.Length == 0 || value.Length > MaxValueLength || value.Any(char.IsControl))
        {
            return false;
        }

        filter = new ColumnFilter(key, value);
        return true;
    }

    public static IReadOnlyList<ColumnFilter> Parse(IEnumerable<string>? filters) =>
        (filters ?? [])
            .Select(f => TryParse(f, out var filter) ? filter : null)
            .OfType<ColumnFilter>()
            .Take(MaxFilters)
            .ToList();

    /// <summary>True when the row contains the search text (anywhere it is shown) and passes every column filter.</summary>
    public static bool Matches(FindingRawRow row, IReadOnlyDictionary<string, object?> data, string? search, IReadOnlyList<ColumnFilter> filters)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(filters);

        foreach (var filter in filters)
        {
            if (!data.TryGetValue(filter.Key, out var value) || !Values(value).Any(v => string.Equals(v, filter.Value, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        var text = search?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        return Searchable(row, data).Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The distinct values of each requested column with how many rows show them (most common first, at most
    /// <see cref="MaxOptionsPerKey"/>), for the filter dropdowns. Placeholders ("—", empty) and very long values are left out.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<CountDto>> Options(IEnumerable<IReadOnlyDictionary<string, object?>> rows, IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(keys);
        var counts = keys.Where(IsKey).Distinct(StringComparer.Ordinal).Take(MaxOptionKeys)
            .ToDictionary(k => k, _ => new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase), StringComparer.Ordinal);

        foreach (var data in rows)
        {
            foreach (var (key, values) in counts)
            {
                if (!data.TryGetValue(key, out var value))
                {
                    continue;
                }

                foreach (var option in Values(value).Where(v => v.Length is > 0 and <= MaxOptionLength && v != "—").Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    values[option] = values.GetValueOrDefault(option) + 1;
                }
            }
        }

        return counts.ToDictionary(
            c => c.Key,
            c => (IReadOnlyList<CountDto>)c.Value
                .Select(v => new CountDto(v.Key, v.Value))
                .OrderByDescending(v => v.Value)
                .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .Take(MaxOptionsPerKey)
                .ToList(),
            StringComparer.Ordinal);
    }

    /// <summary>Every text the row shows: Alert ID, title, note, status, severity and each column value (not the tones).</summary>
    private static IEnumerable<string> Searchable(FindingRawRow row, IReadOnlyDictionary<string, object?> data)
    {
        yield return row.Reference;
        yield return row.Title;
        yield return FindingColumns.StatusLabel(row.Status);
        yield return row.Severity.ToString();
        if (row.Note is { Length: > 0 } note)
        {
            yield return note;
        }

        foreach (var (key, value) in data)
        {
            if (key.EndsWith(EvidenceColumns.ToneSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var text in Values(value))
            {
                yield return text;
            }
        }
    }

    /// <summary>A cell value as text: a string, a number, or each item of a list.</summary>
    private static IEnumerable<string> Values(object? value)
    {
        switch (value)
        {
            case null:
                yield break;
            case string text:
                yield return text;
                break;
            case IFormattable formattable:
                yield return formattable.ToString(null, CultureInfo.InvariantCulture);
                break;
            case IEnumerable items:
                foreach (var item in items)
                {
                    if (item is string s)
                    {
                        yield return s;
                    }
                    else if (item is IFormattable f)
                    {
                        yield return f.ToString(null, CultureInfo.InvariantCulture);
                    }
                }

                break;
            default:
                yield return value.ToString() ?? string.Empty;
                break;
        }
    }
}
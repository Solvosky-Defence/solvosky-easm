using System.Text.Json;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>
/// Shared reader for sub-modules whose scanners store their results as evidence (Email Security, InfraSight).
/// It only parses; each sub-module's own columns class (Modules/&lt;Module&gt;/&lt;SubModule&gt;Columns.cs) decides
/// which columns and KPI groups it shows. Evidence JSON:
/// <c>{"summary", "grade", "columns": {key: {"text", "tone", "items"?}}, "facets": {key: value | [values]}, "checks"}</c>.
/// Each column gives data[key] = text (or the item list) and data[key + "Tone"] = good | warn | bad | neutral.
/// Everything read here was written by our own scanners, but it is still checked: plain keys only, known tones,
/// bounded sizes.
/// </summary>
public static class EvidenceColumns
{
    public const string ToneSuffix = "Tone";

    private const int MaxColumns = 20;
    private const int MaxItems = 60;
    private const int MaxFacetValues = 100;
    private const int MaxKeyLength = 40;

    private static readonly HashSet<string> Tones = new(StringComparer.Ordinal) { "good", "warn", "bad", "neutral" };

    /// <param name="columns">The column keys the sub-module owns; any other key in the evidence is ignored.</param>
    public static void Fill(IDictionary<string, object?> data, FindingRawRow row, IReadOnlyCollection<string> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        data["domain"] = row.AssetValue;
        data["note"] = row.Note ?? string.Empty;
        data["detected"] = FindingColumns.IstDate(row.FirstSeenAt);

        var evidence = Read(row.Evidence);
        data["summary"] = evidence.Summary;
        data["grade"] = evidence.Grade;
        foreach (var (key, cell) in evidence.Columns)
        {
            if (!columns.Contains(key) || data.ContainsKey(key))
            {
                continue;
            }

            data[key] = cell.Items is { } items ? items : cell.Text;
            data[key + ToneSuffix] = cell.Tone;
        }
    }

    /// <summary>Text of one evidence column, or null.</summary>
    public static string? ColumnText(string? evidenceJson, string key) =>
        Read(evidenceJson).Columns.TryGetValue(key, out var cell) ? cell.Text : null;

    /// <summary>Status line of a finding (Spoofable, BIMI ready …), for the KPI cards.</summary>
    public static string Summary(string? evidenceJson) => Read(evidenceJson).Summary;

    /// <summary>
    /// KPI and chart groups of a finding (only the <paramref name="groups"/> the sub-module owns): each facet value,
    /// or each value of a list facet, counts once.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Facets(string? evidenceJson, IReadOnlyCollection<string> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return Read(evidenceJson).Facets.Where(f => groups.Contains(f.Key)).ToDictionary(f => f.Key, f => f.Value, StringComparer.Ordinal);
    }

    private sealed record Cell(string Text, string Tone, IReadOnlyList<string>? Items);

    private sealed record Parsed(
        string Summary,
        string? Grade,
        IReadOnlyDictionary<string, Cell> Columns,
        IReadOnlyDictionary<string, IReadOnlyList<string>> Facets);

    private static Parsed Read(string? json)
    {
        var columns = new Dictionary<string, Cell>(StringComparer.Ordinal);
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var empty = new Parsed("Not scanned", null, columns, facets);
        if (string.IsNullOrWhiteSpace(json))
        {
            return empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return empty;
            }

            if (root.TryGetProperty("columns", out var cells) && cells.ValueKind == JsonValueKind.Object)
            {
                foreach (var cell in cells.EnumerateObject().Take(MaxColumns))
                {
                    var text = Text(cell.Value, "text");
                    if (text is null || !IsPlainKey(cell.Name))
                    {
                        continue;
                    }

                    var tone = Text(cell.Value, "tone");
                    var items = cell.Value.TryGetProperty("items", out var list) ? Strings(list, MaxItems) : null;
                    columns[cell.Name] = new Cell(text, tone is not null && Tones.Contains(tone) ? tone : "neutral", items);
                }
            }

            if (root.TryGetProperty("facets", out var groups) && groups.ValueKind == JsonValueKind.Object)
            {
                foreach (var facet in groups.EnumerateObject().Take(MaxColumns))
                {
                    if (IsPlainKey(facet.Name) && Strings(facet.Value, MaxFacetValues) is { Count: > 0 } values)
                    {
                        facets[facet.Name] = values;
                    }
                }
            }

            return new Parsed(Text(root, "summary") ?? "Not scanned", Text(root, "grade"), columns, facets);
        }
        catch (JsonException)
        {
            return empty;
        }
    }

    private static bool IsPlainKey(string key) => key.Length is > 0 and <= MaxKeyLength && key.All(char.IsAsciiLetter);

    /// <summary>A string, or an array of strings (other values are skipped).</summary>
    private static List<string>? Strings(JsonElement element, int max) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Array => element.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).Take(max).ToList(),
        _ => null,
    };

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
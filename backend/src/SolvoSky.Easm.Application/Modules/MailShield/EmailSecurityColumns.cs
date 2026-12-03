using System.Text.Json;

using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.MailShield;

/// <summary>
/// Table columns of the Email Security sub-modules (Email Spoofing, Mail Security, BIMI Records). The scanners
/// store the cell values in the finding evidence: {"summary", "grade", "columns": {key: {"text", "tone"}}, "checks"}.
/// Each column gives data[key] = text and data[key + "Tone"] = good | warn | bad | neutral (the pill colour).
/// </summary>
public static class EmailSecurityColumns
{
    public const string ToneSuffix = "Tone";

    private static readonly HashSet<string> Tones = new(StringComparer.Ordinal) { "good", "warn", "bad", "neutral" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        data["domain"] = row.AssetValue;
        data["note"] = row.Note ?? string.Empty;
        data["detected"] = FindingColumns.IstDate(row.FirstSeenAt);

        var evidence = Read(row.Evidence);
        data["summary"] = evidence.Summary;
        data["grade"] = evidence.Grade;
        foreach (var (key, (text, tone)) in evidence.Columns)
        {
            if (data.ContainsKey(key))
            {
                continue;
            }

            data[key] = text;
            data[key + ToneSuffix] = tone;
        }
    }

    /// <summary>Spoofing status (or summary) of a finding, for the KPI cards.</summary>
    public static string Summary(string? evidenceJson) => Read(evidenceJson).Summary;

    private sealed record Parsed(string Summary, string? Grade, IReadOnlyDictionary<string, (string Text, string Tone)> Columns);

    private static Parsed Read(string? json)
    {
        var columns = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Parsed("Not scanned", null, columns);
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var summary = Text(root, "summary") ?? "Not scanned";
            var grade = Text(root, "grade");
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("columns", out var cells) && cells.ValueKind == JsonValueKind.Object)
            {
                foreach (var cell in cells.EnumerateObject().Take(20))
                {
                    var text = Text(cell.Value, "text");
                    // Only plain column keys (letters) from the scanner's evidence; nothing can overwrite id, severity …
                    if (text is null || cell.Name.Length > 40 || !cell.Name.All(char.IsAsciiLetter))
                    {
                        continue;
                    }

                    var tone = Text(cell.Value, "tone");
                    columns[cell.Name] = (text, tone is not null && Tones.Contains(tone) ? tone : "neutral");
                }
            }

            return new Parsed(summary, grade, columns);
        }
        catch (JsonException)
        {
            return new Parsed("Not scanned", null, columns);
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

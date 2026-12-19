using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.InfraSight;

/// <summary>Table columns and KPI groups of InfraSight › Tech Stack (keys match catalog.column_definitions and the frontend view spec): technologies, main category and version status of each host.</summary>
public static partial class TechStackColumns
{
    /// <summary>Support ending within this many days counts as "EOL approaching".</summary>
    public const int ApproachingDays = 180;

    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "technology", "category", "versionState" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "category", "versionState", "technology" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        EvidenceColumns.Fill(data, row, Columns);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        data["lifecycle"] = Lifecycle(row.Evidence, today);
    }

    /// <summary>
    /// Lifecycle badges of a host from its technologies: "2 EOL", "3 Outdated", "1 EOL approaching" – or
    /// "All supported" when none applies and at least one version was checked, "Not verifiable" when no version
    /// was disclosed. Rows scanned before the technology list was stored are read from their evidence cards.
    /// </summary>
    public static IReadOnlyList<string> Lifecycle(string? evidence, DateOnly today)
    {
        var techs = Read(evidence);
        if (techs.Count == 0)
        {
            return ["Not verifiable"];
        }

        var endOfLife = techs.Count(t => t.Status == "End-of-life");
        var outdated = techs.Count(t => t.Status == "Outdated");
        var approaching = techs.Count(t =>
            t.Status is not ("End-of-life" or "Outdated")
            && t.SupportEnds is { } end && end >= today && end.DayNumber - today.DayNumber <= ApproachingDays);

        var badges = new List<string>();
        if (endOfLife > 0)
        {
            badges.Add($"{endOfLife} EOL");
        }

        if (outdated > 0)
        {
            badges.Add($"{outdated} Outdated");
        }

        if (approaching > 0)
        {
            badges.Add($"{approaching} EOL approaching");
        }

        if (badges.Count == 0)
        {
            badges.Add(techs.Any(t => t.Status is "Up to date" or "Supported") ? "All supported" : "Not verifiable");
        }

        return badges;
    }

    private sealed record Tech(string Status, DateOnly? SupportEnds);

    private static List<Tech> Read(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return [];
            }

            var list = new List<Tech>();
            if (root.TryGetProperty("technologies", out var technologies) && technologies.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in technologies.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.Object))
                {
                    list.Add(new Tech(Text(t, "lifecycle") ?? string.Empty, Date(Text(t, "supportEnds"))));
                }

                return list;
            }

            // Older rows: one card per technology after the "Web response" card.
            if (root.TryGetProperty("checks", out var checks) && checks.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in checks.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object))
                {
                    if (Text(c, "name") is null or "Web response")
                    {
                        continue;
                    }

                    DateOnly? until = null;
                    if (c.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var line in lines.EnumerateArray().Where(l => l.ValueKind == JsonValueKind.String))
                        {
                            if (SupportedUntil().Match(line.GetString()!) is { Success: true } m)
                            {
                                until = Date(m.Groups[1].Value);
                            }
                        }
                    }

                    list.Add(new Tech(Text(c, "status") ?? string.Empty, until));
                }
            }

            return list;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? Date(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    [GeneratedRegex(@"is supported until (\d{4}-\d{2}-\d{2})\.")]
    private static partial Regex SupportedUntil();
}
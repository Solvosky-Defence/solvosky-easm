using System.Globalization;
using System.Text.Json;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// Reads OSV.dev's answer for one npm package version (POST /v1/query). Every text is cleaned and size-capped; withdrawn
/// advisories and advisories for another package are left out.
/// </summary>
internal static class OsvParser
{
    private const int MaxAdvisories = 100;
    private const int MaxReferences = 4;
    private const int MaxSummary = 240;

    /// <summary>The advisories of <paramref name="package"/> at <paramref name="version"/>, most severe first.</summary>
    /// <exception cref="JsonException">The answer is not OSV's JSON.</exception>
    public static IReadOnlyList<LibraryAdvisory> Parse(byte[] json, string package, string version)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentException.ThrowIfNullOrWhiteSpace(package);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        var advisories = new List<LibraryAdvisory>();
        if (!document.RootElement.TryGetProperty("vulns", out var vulns) || vulns.ValueKind != JsonValueKind.Array)
        {
            return advisories; // {} = no known advisory
        }

        foreach (var vuln in vulns.EnumerateArray().Take(MaxAdvisories))
        {
            if (Read(vuln, package, version) is { } advisory && advisories.All(a => a.Id != advisory.Id))
            {
                advisories.Add(advisory);
            }
        }

        return advisories
            .OrderByDescending(a => a.Severity)
            .ThenByDescending(a => a.Published)
            .ToList();
    }

    private static LibraryAdvisory? Read(JsonElement vuln, string package, string version)
    {
        if (vuln.ValueKind != JsonValueKind.Object || Text(vuln, "id", 60) is not { } id || vuln.TryGetProperty("withdrawn", out _))
        {
            return null;
        }

        var affected = Affected(vuln, package);
        if (affected.Count == 0)
        {
            return null;
        }

        var cves = vuln.TryGetProperty("aliases", out var aliases) && aliases.ValueKind == JsonValueKind.Array
            ? aliases.EnumerateArray()
                .Where(a => a.ValueKind == JsonValueKind.String)
                .Select(a => a.GetString()!)
                .Where(a => a.StartsWith("CVE-", StringComparison.Ordinal) && a.Length <= 20)
                .Distinct(StringComparer.Ordinal)
                .ToList()
            : [];
        if (id.StartsWith("CVE-", StringComparison.Ordinal) && !cves.Contains(id))
        {
            cves.Insert(0, id);
        }

        var summary = Text(vuln, "summary", MaxSummary) ?? Text(vuln, "details", MaxSummary) ?? "Security weakness in this version";
        var published = Text(vuln, "published", 40) is { } at && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? DateOnly.FromDateTime(date.UtcDateTime)
            : (DateOnly?)null;
        return new LibraryAdvisory(id, cves, summary, Severity(vuln), FixedAfter(affected, version), published, References(vuln));
    }

    /// <summary>The "affected" entries of this npm package.</summary>
    private static List<JsonElement> Affected(JsonElement vuln, string package)
    {
        if (!vuln.TryGetProperty("affected", out var affected) || affected.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return affected.EnumerateArray()
            .Where(a => a.ValueKind == JsonValueKind.Object
                && a.TryGetProperty("package", out var p) && p.ValueKind == JsonValueKind.Object
                && string.Equals(Text(p, "ecosystem", 20), "npm", StringComparison.Ordinal)
                && string.Equals(Text(p, "name", 214), package, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// GitHub's rating ("CRITICAL", "HIGH", "MODERATE", "LOW"); without one, Medium – an advisory is never shown as
    /// harmless only because it has no rating yet.
    /// </summary>
    private static FindingSeverity Severity(JsonElement vuln) =>
        vuln.TryGetProperty("database_specific", out var extra) && extra.ValueKind == JsonValueKind.Object
            ? Text(extra, "severity", 20)?.ToUpperInvariant() switch
            {
                "CRITICAL" => FindingSeverity.Critical,
                "HIGH" => FindingSeverity.High,
                "LOW" => FindingSeverity.Low,
                _ => FindingSeverity.Medium,
            }
            : FindingSeverity.Medium;

    /// <summary>The lowest fixed version above <paramref name="version"/> (the update that removes this advisory).</summary>
    private static string? FixedAfter(IEnumerable<JsonElement> affected, string version)
    {
        string? best = null;
        foreach (var entry in affected)
        {
            if (!entry.TryGetProperty("ranges", out var ranges) || ranges.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var range in ranges.EnumerateArray())
            {
                if (range.ValueKind != JsonValueKind.Object || !range.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var change in events.EnumerateArray())
                {
                    if (change.ValueKind == JsonValueKind.Object
                        && Text(change, "fixed", 40) is { } fixedIn
                        && SoftwareVersion.IsVersion(fixedIn)
                        && SoftwareVersion.Compare(fixedIn, version) > 0
                        && (best is null || SoftwareVersion.Compare(fixedIn, best) < 0))
                    {
                        best = fixedIn;
                    }
                }
            }
        }

        return best;
    }

    private static IReadOnlyList<string> References(JsonElement vuln)
    {
        if (!vuln.TryGetProperty("references", out var references) || references.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        // The advisory first, then the fix; only http/https pages.
        return references.EnumerateArray()
            .Where(r => r.ValueKind == JsonValueKind.Object)
            .Select(r => (Type: Text(r, "type", 20) ?? string.Empty, Url: Text(r, "url", 400)))
            .Where(r => r.Url is not null && Uri.TryCreate(r.Url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
            .OrderBy(r => r.Type switch { "ADVISORY" => 0, "FIX" => 1, "WEB" => 2, _ => 3 })
            .Select(r => r.Url!)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxReferences)
            .ToList();
    }

    private static string? Text(JsonElement element, string name, int max) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && OutboundSafety.CleanText(value.GetString(), max) is { Length: > 0 } text
                ? text
                : null;
}
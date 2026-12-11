using System.Globalization;
using System.Text;
using System.Text.Json;

using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

/// <summary>
/// Reads an NVD API 2.0 answer and keeps what concerns one product. Rejected CVEs, CVEs without a usable version for the
/// product and malformed entries are left out. Text is cleaned and bounded; only https links are kept.
/// </summary>
internal static class NvdParser
{
    private const int MaxDescription = 1500;
    private const int MaxLinks = 5;
    private const int MaxUrl = 300;
    private const int MaxRanges = 400;
    private const int MaxReferences = 30;
    private const int MaxTags = 6;

    public static (int Total, IReadOnlyList<CveRecord> Cves) Parse(byte[] json, SoftwareProduct product)
    {
        ArgumentNullException.ThrowIfNull(product);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("totalResults", out var totalValue) || !totalValue.TryGetInt32(out var total)
            || !root.TryGetProperty("vulnerabilities", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Not an NVD CVE answer.");
        }

        var cves = new List<CveRecord>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("cve", out var cve) && cve.ValueKind == JsonValueKind.Object
                && Read(cve, product) is { } record)
            {
                cves.Add(record);
            }
        }

        return (total, cves);
    }

    private static CveRecord? Read(JsonElement cve, SoftwareProduct product)
    {
        if (GeoHttp.Text(cve, "id") is not { Length: <= 30 } id || !id.StartsWith("CVE-", StringComparison.Ordinal)
            || GeoHttp.Text(cve, "vulnStatus") == "Rejected"
            || !DateTimeOffset.TryParse(GeoHttp.Text(cve, "published"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var published))
        {
            return null;
        }

        // NVD's own analysis when there is one; else the versions the vendor wrote into the CVE.
        var analysed = cve.TryGetProperty("configurations", out var configurations) && configurations.ValueKind == JsonValueKind.Array && configurations.GetArrayLength() > 0;
        var ranges = analysed ? FromConfigurations(configurations, product) : FromVendor(cve, product);
        if (ranges.Count == 0)
        {
            return null;
        }

        var exploits = new List<string>();
        var advisories = new List<string>();
        var references = new List<CveReference>();
        var patch = false;
        foreach (var reference in Items(cve, "references"))
        {
            var tags = Items(reference, "tags").Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!).ToList();
            patch |= tags.Contains("Patch");
            if (Link(GeoHttp.Text(reference, "url")) is not { } url)
            {
                continue;
            }

            if (references.Count < MaxReferences && references.All(r => r.Url != url))
            {
                references.Add(new CveReference(
                    url,
                    tags.Select(t => OutboundSafety.CleanText(t, 40)).OfType<string>().Distinct(StringComparer.Ordinal).Take(MaxTags).ToList()));
            }

            if (tags.Contains("Exploit"))
            {
                Add(exploits, url);
            }
            else if (tags.Contains("Vendor Advisory") || tags.Contains("Patch") || tags.Contains("Release Notes") || tags.Count == 0)
            {
                Add(advisories, url);
            }
        }

        var description = OutboundSafety.CleanText(
            Items(cve, "descriptions").Where(d => GeoHttp.Text(d, "lang") == "en").Select(d => GeoHttp.Text(d, "value")).FirstOrDefault(), MaxDescription);
        var knownExploit = GeoHttp.Text(cve, "cisaExploitAdd") is { } added
            ? new KnownExploit(Day(added), Day(GeoHttp.Text(cve, "cisaActionDue")), Ransomware: false, OutboundSafety.CleanText(GeoHttp.Text(cve, "cisaRequiredAction"), 400))
            : null;
        return new CveRecord(
            id,
            published,
            description ?? "No description yet.",
            Cvss(cve),
            Weaknesses(cve),
            Items(cve, "cveTags").SelectMany(t => Items(t, "tags")).Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == "disputed"),
            knownExploit,
            Exploitation(cve),
            exploits,
            advisories,
            patch,
            !analysed,
            ranges,
            DateTimeOffset.TryParse(GeoHttp.Text(cve, "lastModified"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var modified) ? modified : null,
            Ssvc(cve),
            references);
    }

    // ── Versions ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>NVD "configurations": CPE names with version ranges; the other side of an AND is a condition.</summary>
    private static List<AffectedRange> FromConfigurations(JsonElement configurations, SoftwareProduct product)
    {
        var ranges = new List<AffectedRange>();
        foreach (var configuration in configurations.EnumerateArray())
        {
            var nodes = Items(configuration, "nodes").ToList();
            if (nodes.Any(n => n.TryGetProperty("negate", out var negate) && negate.ValueKind == JsonValueKind.True))
            {
                continue;
            }

            var all = GeoHttp.Text(configuration, "operator") == "AND";
            for (var i = 0; i < nodes.Count; i++)
            {
                string? condition = null;
                string? system = null;
                if (all && nodes.Count > 1)
                {
                    var others = nodes.Where((_, index) => index != i).SelectMany(n => Items(n, "cpeMatch"))
                        .Select(m => Cpe(GeoHttp.Text(m, "criteria"))).OfType<string[]>().ToList();
                    if (others.Count > 0 && !others.Any(c => IsProduct(c, product)))
                    {
                        system = SystemOf(others);
                        condition = system == "windows" ? "Microsoft Windows" : Names(others);
                    }
                }

                foreach (var match in Items(nodes[i], "cpeMatch"))
                {
                    if (ranges.Count < MaxRanges
                        && match.TryGetProperty("vulnerable", out var vulnerable) && vulnerable.ValueKind == JsonValueKind.True
                        && Cpe(GeoHttp.Text(match, "criteria")) is { } cpe && IsProduct(cpe, product)
                        && Range(match, cpe, product, condition, system) is { } range
                        && !ranges.Contains(range))
                    {
                        ranges.Add(range);
                    }
                }
            }
        }

        return ranges;
    }

    private static AffectedRange? Range(JsonElement match, string[] cpe, SoftwareProduct product, string? condition, string? system)
    {
        // Editions with their own version numbers (NGINX Plus, commercial builds) are other products.
        var edition = cpe[9];
        if (edition is not ("*" or "-" or "open_source" or "open-source" or "community" or "free" or "lts" or "oss"))
        {
            return null;
        }

        if (condition is null && cpe[10] == "windows")
        {
            (condition, system) = ("Microsoft Windows", "windows");
        }

        var longTerm = product.LongTermReleases && edition == "lts";
        var regular = product.LongTermReleases && edition == "-";
        var version = cpe[5];
        if (version == "-")
        {
            return null; // "version not specified"
        }

        if (version != "*")
        {
            var update = cpe[6];
            var exact = update is "*" or "-" ? version : version + update;
            return SoftwareVersion.IsVersion(exact)
                ? new AffectedRange(exact, null, true, null, null, condition, system, longTerm, regular)
                : null;
        }

        var from = Bound(match, "versionStartIncluding");
        var after = Bound(match, "versionStartExcluding");
        var before = Bound(match, "versionEndExcluding");
        var upTo = Bound(match, "versionEndIncluding");
        return from is null && after is null && before is null && upTo is null
            ? null
            : new AffectedRange(null, from ?? after, after is null, before, upTo, condition, system, longTerm, regular);
    }

    private static string? Bound(JsonElement match, string name) =>
        GeoHttp.Text(match, name) is { } value && SoftwareVersion.IsVersion(value) ? value : null;

    /// <summary>The vendor's own list ("affected" of the CVE record): entries marked affected for this product.</summary>
    private static List<AffectedRange> FromVendor(JsonElement cve, SoftwareProduct product)
    {
        var ranges = new List<AffectedRange>();
        foreach (var data in Items(cve, "affected").SelectMany(a => Items(a, "affectedData")))
        {
            if (!product.IsVendorName(GeoHttp.Text(data, "vendor"), GeoHttp.Text(data, "product")))
            {
                continue;
            }

            foreach (var version in Items(data, "versions"))
            {
                if (ranges.Count < MaxRanges && GeoHttp.Text(version, "status") == "affected" && GeoHttp.Text(version, "versionType") != "git"
                    && VendorRange(GeoHttp.Text(version, "version"), GeoHttp.Text(version, "lessThan"), GeoHttp.Text(version, "lessThanOrEqual")) is { } range
                    && !ranges.Contains(range))
                {
                    ranges.Add(range);
                }
            }
        }

        return ranges;
    }

    /// <summary>"8.1.*" to "8.1.29" → from 8.1 before 8.1.29; "0" or "*" = no lower limit; "8.1.*" as an end = before 8.2.</summary>
    internal static AffectedRange? VendorRange(string? version, string? lessThan, string? lessThanOrEqual)
    {
        var start = version?.Trim().TrimStart('v') ?? string.Empty;
        var line = start.EndsWith(".*", StringComparison.Ordinal);
        string? from = start is "0" or "*" or "n/a" or "unspecified" or "" ? null : line ? start[..^2] : start;
        if (from is not null && (!SoftwareVersion.IsVersion(from) || from.Any(c => char.IsWhiteSpace(c) || c is '<' or '>' or ',')))
        {
            return null;
        }

        if (lessThan is null && lessThanOrEqual is null)
        {
            return from is null || line ? null : new AffectedRange(from, null, true, null, null);
        }

        var before = End(lessThan);
        string? upTo = null;
        if (End(lessThanOrEqual) is { } end)
        {
            if (end.WholeLine)
            {
                before ??= end;
            }
            else
            {
                upTo = end.Version;
            }
        }

        return from is null && before is null && upTo is null ? null : new AffectedRange(null, from, true, before?.Version, upTo);
    }

    /// <param name="WholeLine">"8.1.*" was given: the version is the start of the next line (8.2).</param>
    private sealed record RangeEnd(string Version, bool WholeLine);

    private static RangeEnd? End(string? text)
    {
        var end = text?.Trim().TrimStart('v');
        if (end is null || !SoftwareVersion.IsVersion(end) || end.Any(char.IsWhiteSpace))
        {
            return null;
        }

        if (!end.EndsWith(".*", StringComparison.Ordinal))
        {
            return new RangeEnd(end, false);
        }

        var parts = end[..^2].Split('.');
        if (!int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var last))
        {
            return null;
        }

        parts[^1] = (last + 1).ToString(CultureInfo.InvariantCulture);
        return new RangeEnd(string.Join('.', parts), true);
    }

    // ── CPE names ────────────────────────────────────────────────────────────────────────────────

    /// <summary>The 13 parts of a CPE 2.3 name ("\\:" and other escaped characters belong to the part), or null.</summary>
    internal static string[]? Cpe(string? criteria)
    {
        if (criteria is not { Length: <= 500 } || !criteria.StartsWith("cpe:2.3:", StringComparison.Ordinal))
        {
            return null;
        }

        var parts = new List<string>(13);
        var part = new StringBuilder();
        for (var i = 0; i < criteria.Length; i++)
        {
            if (criteria[i] == '\\' && i + 1 < criteria.Length)
            {
                part.Append(criteria[++i]);
            }
            else if (criteria[i] == ':')
            {
                parts.Add(part.ToString());
                part.Clear();
            }
            else
            {
                part.Append(criteria[i]);
            }
        }

        parts.Add(part.ToString());
        return parts.Count == 13 ? [.. parts] : null;
    }

    private static bool IsProduct(string[] cpe, SoftwareProduct product) => cpe[2] == "a" && product.CpeNames.Contains($"{cpe[3]}:{cpe[4]}");

    /// <summary>The one operating system all names stand for: "windows", or the start of a Linux name ("alpine", "debian"); else null.</summary>
    private static string? SystemOf(List<string[]> cpes)
    {
        if (cpes.All(c => c[3] == "microsoft" && c[4].StartsWith("windows", StringComparison.Ordinal)))
        {
            return "windows";
        }

        return cpes.All(c => c[2] == "o" && c[4].EndsWith("_linux", StringComparison.Ordinal)) && cpes.Select(c => c[4]).Distinct(StringComparer.Ordinal).Count() == 1
            && cpes[0][4] != "enterprise_linux"
            ? cpes[0][4].Split('_')[0]
            : null;
    }

    private static string Names(List<string[]> cpes)
    {
        var names = cpes.Select(c => Title(c[4])).Distinct(StringComparer.Ordinal).ToList();
        return string.Join(", ", names.Take(3)) + (names.Count > 3 ? " …" : string.Empty);
    }

    private static string Title(string name) => OutboundSafety.CleanText(name.Replace('_', ' '), 40) ?? "other software";

    // ── Scores and text ──────────────────────────────────────────────────────────────────────────

    /// <summary>CVSS 3.1 first (what most tools show), then 3.0, 4.0 and 2.0; NVD's own score before the vendor's.</summary>
    private static CvssScore? Cvss(JsonElement cve)
    {
        if (!cve.TryGetProperty("metrics", out var metrics) || metrics.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in new[] { "cvssMetricV31", "cvssMetricV30", "cvssMetricV40", "cvssMetricV2" })
        {
            foreach (var metric in Items(metrics, name).OrderBy(m => GeoHttp.Text(m, "type") == "Primary" ? 0 : 1))
            {
                if (!metric.TryGetProperty("cvssData", out var data) || data.ValueKind != JsonValueKind.Object
                    || GeoHttp.Number(data, "baseScore") is not { } score || score is < 0 or > 10)
                {
                    continue;
                }

                return new CvssScore(
                    score,
                    GeoHttp.Text(data, "version") is { Length: <= 5 } version ? version : "?",
                    OutboundSafety.CleanText(GeoHttp.Text(data, "vectorString"), 200) ?? string.Empty,
                    Word(GeoHttp.Text(data, "attackVector") ?? GeoHttp.Text(data, "accessVector")),
                    Word(GeoHttp.Text(data, "attackComplexity") ?? GeoHttp.Text(data, "accessComplexity")),
                    Word(GeoHttp.Text(data, "privilegesRequired") ?? GeoHttp.Text(data, "authentication")),
                    Word(GeoHttp.Text(data, "userInteraction")));
            }
        }

        return null;
    }

    /// <summary>"ADJACENT_NETWORK" → "Adjacent network".</summary>
    private static string? Word(string? value)
    {
        if (OutboundSafety.CleanText(value, 40) is not { Length: > 0 } text)
        {
            return null;
        }

        var lower = text.Replace('_', ' ').ToLowerInvariant();
        return char.ToUpperInvariant(lower[0]) + lower[1..];
    }

    private static List<string> Weaknesses(JsonElement cve) =>
        Items(cve, "weaknesses").SelectMany(w => Items(w, "description"))
            .Select(d => GeoHttp.Text(d, "value"))
            .Where(v => v is { Length: > 4 and <= 12 } && v.StartsWith("CWE-", StringComparison.Ordinal) && v[4..].All(char.IsAsciiDigit))
            .Select(v => v!)
            .Distinct(StringComparer.Ordinal)
            .Take(4)
            .ToList();

    /// <summary>CISA's SSVC "Exploitation" decision (none, poc, active), kept by NVD next to the scores.</summary>
    private static string? Exploitation(JsonElement cve)
    {
        if (!cve.TryGetProperty("metrics", out var metrics) || metrics.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var ssvc in Items(metrics, "ssvcV203"))
        {
            var data = ssvc.TryGetProperty("ssvcData", out var inner) && inner.ValueKind == JsonValueKind.Object ? inner : ssvc;
            foreach (var option in Items(data, "options"))
            {
                foreach (var name in new[] { "exploitation", "Exploitation" })
                {
                    if (GeoHttp.Text(option, name)?.ToLowerInvariant() is "none" or "poc" or "active")
                    {
                        return GeoHttp.Text(option, name)!.ToLowerInvariant();
                    }
                }
            }
        }

        return null;
    }

    /// <summary>All three SSVC decision points CISA adds to a CVE (one "options" list of single-key objects).</summary>
    private static SsvcRating? Ssvc(JsonElement cve)
    {
        if (!cve.TryGetProperty("metrics", out var metrics) || metrics.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? exploitation = null;
        string? automatable = null;
        string? impact = null;
        foreach (var ssvc in Items(metrics, "ssvcV203"))
        {
            var data = ssvc.TryGetProperty("ssvcData", out var inner) && inner.ValueKind == JsonValueKind.Object ? inner : ssvc;
            foreach (var option in Items(data, "options"))
            {
                exploitation ??= Option(option, "exploitation", "none", "poc", "active");
                automatable ??= Option(option, "automatable", "yes", "no");
                impact ??= Option(option, "technical impact", "partial", "total") ?? Option(option, "technicalimpact", "partial", "total");
            }
        }

        return exploitation is null && automatable is null && impact is null ? null : new SsvcRating(exploitation, automatable, impact);
    }

    /// <summary>The option's value when its key matches (any letter case) and the value is one of the allowed words.</summary>
    private static string? Option(JsonElement option, string key, params string[] allowed)
    {
        if (option.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in option.EnumerateObject())
        {
            if (string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String
                && property.Value.GetString()?.Trim().ToLowerInvariant() is { } value
                && allowed.Contains(value))
            {
                return value;
            }
        }

        return null;
    }

    private static string? Day(string? value) =>
        value is { Length: >= 10 } && DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;

    private static void Add(List<string> links, string url)
    {
        if (links.Count < MaxLinks && !links.Contains(url))
        {
            links.Add(url);
        }
    }

    private static string? Link(string? url) =>
        url is { Length: <= MaxUrl } && Uri.TryCreate(url, UriKind.Absolute, out var link) && link.Scheme == Uri.UriSchemeHttps && link.UserInfo.Length == 0
            ? link.AbsoluteUri
            : null;

    private static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : Enumerable.Empty<JsonElement>();
}
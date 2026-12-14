using System.Text.RegularExpressions;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// Table columns and KPI groups of VulnIntel › Vulnerabilities (keys match catalog.column_definitions and the frontend
/// view spec): one row per CVE, software and server.
/// </summary>
public static partial class VulnerabilitiesColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence. "where" is the line under the address (the site, e.g.
    /// "shop.example.com +1"), "vendor" the company that makes the software, "flags" the line under the CVE number (used in attacks, exploit public, how sure the match is).
    /// </summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "ip", "where", "vendor", "cve", "flags", "description", "epss", "cvss" };

    /// <summary>Summary groups behind its KPI cards: exploit and patch (Yes / No), software and confidence (Version match / Possible).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "exploit", "patch", "software", "confidence" };

    /// <summary>Summary group "age": how long open vulnerabilities have been known here (India dates).</summary>
    public const string AgeGroup = "age";

    public static string AgeBand(DateTimeOffset firstSeenAt, DateOnly today) =>
        (today.DayNumber - DateOnly.FromDateTime(firstSeenAt.ToOffset(IstCalendar.Offset).DateTime).DayNumber) switch
        {
            < 7 => "Under 7 days",
            < 30 => "7–30 days",
            < 90 => "30–90 days",
            _ => "Over 90 days",
        };

    private static readonly string[] SoftwareGroup = ["software"];

    /// <summary>A host name, optionally with "+N" more hosts ("shop.example.com +1").</summary>
    [GeneratedRegex(@"^[a-z0-9-]+(?:\.[a-z0-9-]+)+(?: \+\d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SiteRegex();

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        EvidenceColumns.Fill(data, row, Columns);
        data["where"] = SiteOnly(data.TryGetValue("where", out var where) ? where as string : null);
        if (EvidenceColumns.Facets(row.Evidence, SoftwareGroup).TryGetValue("software", out var products))
        {
            data["software"] = products; // not a column: kept for search and the CSV export
        }

        // Rows saved before the Vendor column: the vendor of the software the row is about.
        if ((!data.TryGetValue("vendor", out var vendor) || vendor is not string { Length: > 0 })
            && EvidenceColumns.Facets(row.Evidence, SoftwareGroup).TryGetValue("software", out var software)
            && SoftwareVendors.Of(software.FirstOrDefault()) is { } known)
        {
            data["vendor"] = known;
            data["vendor" + EvidenceColumns.ToneSuffix] = "neutral";
        }
    }

    /// <summary>
    /// The site part of the line under the address. Rows saved before the change read "site · software" or only the
    /// software name: the software is left out (it is shown in the expanded row).
    /// </summary>
    public static string SiteOnly(string? where)
    {
        var site = where?.Split(" · ", 2)[0].Trim() ?? string.Empty;
        return SiteRegex().IsMatch(site) ? site : string.Empty;
    }
}
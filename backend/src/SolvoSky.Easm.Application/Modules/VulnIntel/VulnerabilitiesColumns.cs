using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// Table columns and KPI groups of VulnIntel › Vulnerabilities (keys match catalog.column_definitions and the frontend
/// view spec): one row per CVE, software and server.
/// </summary>
public static class VulnerabilitiesColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence. "where" is the line under the address (site and software
    /// version), "vendor" the company that makes the software, "flags" the line under the CVE number (used in attacks, exploit public, how sure the match is).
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

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        EvidenceColumns.Fill(data, row, Columns);

        // Rows saved before the Vendor column: the vendor of the software the row is about.
        if ((!data.TryGetValue("vendor", out var vendor) || vendor is not string { Length: > 0 })
            && EvidenceColumns.Facets(row.Evidence, SoftwareGroup).TryGetValue("software", out var software)
            && SoftwareVendors.Of(software.FirstOrDefault()) is { } known)
        {
            data["vendor"] = known;
            data["vendor" + EvidenceColumns.ToneSuffix] = "neutral";
        }
    }
}
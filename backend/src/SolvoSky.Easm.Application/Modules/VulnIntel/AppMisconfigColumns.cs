using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// Table columns and KPI groups of Vulnerability Radar › App Misconfiguration (keys match catalog.column_definitions and
/// the frontend view spec): one row per web site and misconfiguration (per file for exposed files); the domain comes from
/// the asset, the row details from the evidence's "detail".
/// </summary>
public static class AppMisconfigColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence: the finding's title, its category and the affected address.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "finding", "category", "url" };

    /// <summary>Summary groups behind its KPI cards and charts: category, finding (title), site (each site with an issue) and OWASP category.</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "category", "finding", "site", "owasp" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
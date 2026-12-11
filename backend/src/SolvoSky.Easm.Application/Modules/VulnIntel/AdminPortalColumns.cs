using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// Table columns and KPI groups of VulnIntel › Admin Portal (keys match catalog.column_definitions and the frontend
/// view spec): one row per admin portal (tool and address) on a web site; the domain comes from the asset.
/// </summary>
public static class AdminPortalColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence: the address, the tool, how it answered and the real login address (opened from the Path cell).</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "path", "portal", "access", "login" };

    /// <summary>Summary groups behind its KPI cards and charts: portal (tool), access (Open without login / Login page exposed / Password prompt), category and domain (each site with a portal).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "portal", "access", "category", "domain" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
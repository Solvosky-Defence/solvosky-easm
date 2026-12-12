using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// Table columns and KPI groups of VulnIntel › Library Scanner (keys match catalog.column_definitions and the frontend
/// view spec): one row per JavaScript library version on a web site; the domain comes from the asset.
/// </summary>
public static class LibraryScannerColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence: the library, its version, the risk and the safe version.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "library", "version", "risk", "fix" };

    /// <summary>Summary groups behind its KPI cards and charts: library, risk (Vulnerable / Outdated) and domain (each site with a finding).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "library", "risk", "domain" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
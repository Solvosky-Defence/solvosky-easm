using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.SurfaceWatch;

/// <summary>
/// Table columns and KPI groups of SurfaceWatch › WAFlyzer (keys match catalog.column_definitions and the frontend
/// view spec): one row per web site – the site, whether a web application firewall was detected, its vendor and the
/// issue found.
/// </summary>
public static class WaflyzerColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "asset", "waf", "vendor", "issue" };

    /// <summary>
    /// Summary groups behind its KPI cards and charts: asset (every checked site), waf (Detected / Not detected),
    /// vendor and blocking (Blocking / Not blocking / Not tested).
    /// </summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "asset", "waf", "vendor", "blocking" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
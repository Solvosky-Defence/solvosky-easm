using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.SurfaceWatch;

/// <summary>
/// Table columns and KPI groups of SurfaceWatch › Header Health (keys match catalog.column_definitions and the
/// frontend view spec): one row per web site and missing or weak security header (header key, impact), plus one
/// "all headers set" row for a site with nothing to fix, so every analysed site is counted.
/// </summary>
public static class HeaderHealthColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "header", "impact" };

    /// <summary>
    /// Summary groups behind its KPI cards and charts: site (every analysed site), check (Missing / Weak / Pass),
    /// header (missing or weak headers only), and once per site its grade band, A+ and vulnerable flags.
    /// </summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "site", "check", "header", "gradeBand", "aplusSite", "vulnerableSite" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.SurfaceWatch;

/// <summary>
/// Table columns and KPI groups of SurfaceWatch › Subdomain Takeover (keys match catalog.column_definitions and the
/// frontend view spec): one row per host whose CNAME points outside the organisation's domain – the subdomain, the
/// CNAME target, the provider and the state (Vulnerable / Dangling / Safe).
/// </summary>
public static class SubdomainTakeoverColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "subdomain", "cname", "provider", "state" };

    /// <summary>Summary groups behind its KPI cards and charts: state (Dangling KPI) and provider (Top Providers).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "state", "provider" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
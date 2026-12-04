using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.InfraSight;

/// <summary>Table columns and KPI groups of InfraSight › Tech Stack (keys match catalog.column_definitions and the frontend view spec): technologies, main category and version status of each host.</summary>
public static class TechStackColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "technology", "category", "versionState" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "category", "versionState", "technology" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}

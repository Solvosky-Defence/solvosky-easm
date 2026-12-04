using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.InfraSight;

/// <summary>Table columns and KPI groups of InfraSight › Historic IP (keys match catalog.column_definitions and the frontend view spec): address, location, network and first / last seen of each host address.</summary>
public static class HistoricIpColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "ip", "location", "provider", "firstSeen", "lastSeen", "ipState" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "host", "ipState", "country", "exposure" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}

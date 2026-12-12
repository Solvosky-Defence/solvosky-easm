using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.InfraSight;

/// <summary>
/// Table columns and KPI groups of InfraSight › IP Tracking (code historic-ip; keys match catalog.column_definitions
/// and the frontend view spec): one row per host with its current address, IP version, ASN, network and location. The full
/// address history stays in the evidence and is shown in the row's details dialog.
/// </summary>
public static class HistoricIpColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence; previousLocation ("Previously Frankfurt, Germany") is the
    /// second line under the location when the location changed.
    /// </summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "ip", "ipVersion", "asn", "provider", "location", "previousLocation" };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "host", "country", "network", "ipChange", "exposure", "previousIp" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
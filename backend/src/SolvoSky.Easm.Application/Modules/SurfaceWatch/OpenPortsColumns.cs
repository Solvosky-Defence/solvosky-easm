using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.SurfaceWatch;

/// <summary>
/// Table columns and KPI groups of SurfaceWatch › Open Ports (keys match catalog.column_definitions and the frontend
/// view spec): one row per IP address and open TCP port – the address, the host names that point to it, the port,
/// the service and the protocol.
/// </summary>
public static class OpenPortsColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "asset", "hosts", "port", "service", "protocol" };

    /// <summary>
    /// Summary groups behind its KPI cards and charts: service (Service Distribution), identified (Verified from the
    /// service's greeting, or "By port") and serviceClass (Common / Other).
    /// </summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "service", "identified", "serviceClass" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
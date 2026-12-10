using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.RepuTrac;

/// <summary>
/// Table columns and KPI groups of RepuTrac › IP Reputation (keys match catalog.column_definitions and the frontend
/// view spec): one row per public IP address – the address, its reputation score (100 = clean) and its country.
/// </summary>
public static class IpReputationColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence. "where" is the line under the address: the blacklists it
    /// is on and the host it belongs to.
    /// </summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "ip", "score", "country", "where" };

    /// <summary>
    /// Summary groups behind its KPI cards and charts: reputation (Clean / Reported / Listed), threats (Spam,
    /// Attacks, Malware; "None" when clean) and country. Sources are named only in the details of a detection.
    /// </summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "reputation", "threats", "country" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
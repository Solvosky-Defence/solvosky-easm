using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.RepuTrac;

/// <summary>
/// Table columns and KPI groups of RepuTrac › Domain Reputation (keys match catalog.column_definitions and the
/// frontend view spec): one row per verified domain or subdomain, plus the subdomains that are listed on their own –
/// trust score (100 = trusted), the number of blocklists it is on and its SSL state.
/// </summary>
public static class DomainReputationColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence (the domain comes from the asset). "where" is the line under
    /// the domain: the blocklists it is on and how many subdomains were checked or are listed.
    /// </summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "score", "blacklists", "ssl", "where" };

    /// <summary>Summary groups behind its KPI cards and charts: reputation (Clean / Listed / Subdomain listed), lists and ssl (Secure / Insecure / Unknown).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "reputation", "lists", "ssl" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row) => EvidenceColumns.Fill(data, row, Columns);
}
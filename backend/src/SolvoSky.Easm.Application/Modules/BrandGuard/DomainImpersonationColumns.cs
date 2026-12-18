using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.BrandGuard;

/// <summary>
/// Table columns and KPI groups of Brand Defense › Domain Impersonation (keys match catalog.column_definitions and the
/// frontend view spec). One row per registered look-alike of a verified domain: the look-alike itself in "domain" (the
/// finding's asset is the customer's own domain, shown as "target" under it), how similar it is, and three symbols –
/// MX (can receive and send mail), Registrar (registration found) and Site (what the web site shows).
/// </summary>
public static class DomainImpersonationColumns
{
    /// <summary>Evidence column holding the look-alike name; it replaces the asset in "domain".</summary>
    public const string LookalikeKey = "lookalike";

    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal)
    {
        LookalikeKey, "similarity", "mx", "registrar", "site", "ip", "location", "registered", "technique", "nameservers", "title",
    };

    /// <summary>
    /// Summary groups behind the KPI cards and charts: mx (Yes / No), site (Phishing / Login page / Brand content / Live /
    /// Parked / Redirect to you / Redirect / No website), technique (Typo, Homoglyph, TLD swap …) and age (New / Recent / Older).
    /// </summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "mx", "site", "technique", "age" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        EvidenceColumns.Fill(data, row, Columns);
        data["target"] = row.AssetValue;
        if (data.TryGetValue(LookalikeKey, out var lookalike) && lookalike is string name && name.Length > 0)
        {
            data["domain"] = name;
        }

        data.Remove(LookalikeKey);
        data.Remove(LookalikeKey + EvidenceColumns.ToneSuffix);
    }
}

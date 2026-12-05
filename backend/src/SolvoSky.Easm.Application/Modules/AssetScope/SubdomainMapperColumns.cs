using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.AssetScope;

/// <summary>Table columns of AssetScope › Subdomain Mapper (keys match catalog.column_definitions).</summary>
public static class SubdomainMapperColumns
{
    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        data["subdomain"] = row.AssetValue;
        data["parentDomain"] = row.RootDomain ?? string.Empty; // second line under the subdomain
        data["note"] = row.Note ?? string.Empty; // kept for export and search; no longer shown under the name
        data["issuedBy"] = row.TlsIssuer ?? "—";
        data["ip"] = row.Addresses.Count == 0 ? "—" : row.Addresses[0];
        data["ips"] = row.Addresses;
        data["state"] = row.AssetState.ToString();
        data["detected"] = FindingColumns.IstDate(row.FirstSeenAt);
    }
}
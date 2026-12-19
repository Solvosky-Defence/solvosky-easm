using System.Text.Json;

using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Modules.BrandGuard;

namespace SolvoSky.Easm.Application.Modules.InfraSight;

/// <summary>
/// Table columns and KPI groups of InfraSight › IP Tracking (code historic-ip; keys match catalog.column_definitions
/// and the frontend view spec): one row per host with its current address, IP version, ASN, network, location (the
/// hosting country's flag) and the number of IP and location changes recorded. The change history stays in the
/// evidence and is shown in the row's details.
/// </summary>
public static class HistoricIpColumns
{
    /// <summary>
    /// Columns this sub-module shows from its scan evidence; previousLocation ("Previously Frankfurt, Germany") is the
    /// second line under the location when the location changed.
    /// </summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal)
    {
        "ip", "ipVersion", "asn", "provider", "location", "previousLocation", "changes", "countryCode",
    };

    /// <summary>Summary groups behind its KPI cards and charts (besides status, severity and the evidence summary).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "host", "country", "network", "ipChange", "exposure", "previousIp" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        EvidenceColumns.Fill(data, row, Columns);

        // Location is the hosting country's flag (ISO code); "City, Country" is its tooltip. Rows scanned before the
        // code was stored use the located country of their current address.
        var place = data.TryGetValue("location", out var text) ? text as string : null;
        var code = data.TryGetValue("countryCode", out var scanned) && DomainImpersonationColumns.IsCountryCode(scanned as string)
            ? (string)scanned!
            : row.CountryCode;
        data.Remove("countryCode");
        data["country"] = place ?? row.CountryName ?? "—";
        data["location"] = code ?? "—";
        data["locationText"] = place ?? "—"; // kept for search and export
        if (!data.ContainsKey("changes"))
        {
            // Scanned before the change log: count what the profile already shows (an earlier IP, an earlier location).
            var count = ChangesFromProfile(row.Evidence);
            data["changes"] = count switch { 0 => "No changes", 1 => "1 change", _ => $"{count} changes" };
        }
    }

    /// <summary>
    /// Changes an older row's profile shows: 1 for a previous IP different from the current one, 1 for a previous
    /// location. The same rule the change log starts from on the next scan, so the count does not jump.
    /// </summary>
    public static int ChangesFromProfile(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return 0;
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("profile", out var profile)
                || profile.ValueKind != JsonValueKind.Object)
            {
                return 0;
            }

            var current = Text(profile, "currentIp");
            var previous = Text(profile, "previousIp");
            var count = previous is not null && current is not null && current != "Not resolving"
                && !string.Equals(previous, current, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            var location = Text(profile, "location");
            var previousLocation = Text(profile, "previousLocation");
            if (previousLocation is not null && location is not null && location != "Unknown"
                && !string.Equals(previousLocation, location, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }

            return count;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    /// <summary>The first address of the IP column ("203.0.113.5 +1" → 203.0.113.5); null when not resolving.</summary>
    public static string? FirstAddress(string? ipText) =>
        string.IsNullOrWhiteSpace(ipText) ? null : ipText.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)[0];
}
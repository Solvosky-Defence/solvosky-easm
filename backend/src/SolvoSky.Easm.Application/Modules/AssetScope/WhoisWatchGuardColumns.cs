using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.AssetScope;

/// <summary>Table columns of AssetScope › WHOIS WatchGuard (keys match catalog.column_definitions).</summary>
public static class WhoisWatchGuardColumns
{
    public static void Fill(IDictionary<string, object?> data, FindingRawRow row, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(row);
        var remaining = FindingColumns.RemainingDays(row.ExpiresAt, today);
        data["domain"] = row.AssetValue;
        data["note"] = row.Note ?? string.Empty;
        data["registrar"] = row.Registrar ?? "Unknown";
        // Location is the hosting country's flag (its ISO code); the tooltip shows "City, Country" or why it is empty.
        data["location"] = row.CountryCode ?? "—";
        data["country"] = row.Location ?? row.CountryName ?? "—";
        data["locationText"] = row.Location ?? "—"; // kept for search and export
        data["registeredAt"] = row.RegisteredAt is { } registered ? FindingColumns.IstDate(registered) : "—";
        data["expiresAt"] = row.ExpiresAt is { } expires ? FindingColumns.IstDate(expires) : "—";
        data["remainingDays"] = remaining; // shown under the expiry date
        data["expiryBand"] = FindingColumns.BandLabel(FindingColumns.Band(remaining));
        data["privacy"] = FindingColumns.PrivacyLabel(row.PrivacyEnabled);
        data["detected"] = FindingColumns.IstDate(row.FirstSeenAt); // when we first found the domain
    }
}
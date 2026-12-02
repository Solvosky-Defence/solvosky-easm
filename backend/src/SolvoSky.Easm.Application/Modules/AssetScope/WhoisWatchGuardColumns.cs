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
        data["remainingDays"] = remaining;
        data["expiresAt"] = row.ExpiresAt is { } expires ? FindingColumns.IstDate(expires) : string.Empty;
        data["expiryBand"] = FindingColumns.BandLabel(FindingColumns.Band(remaining));
        data["privacy"] = FindingColumns.PrivacyLabel(row.PrivacyEnabled);
        data["detected"] = FindingColumns.IstDate(row.RegisteredAt ?? row.FirstSeenAt);
    }
}

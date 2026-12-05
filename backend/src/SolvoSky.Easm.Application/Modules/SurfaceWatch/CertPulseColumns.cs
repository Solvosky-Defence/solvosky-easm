using System.Globalization;

using SolvoSky.Easm.Application.Findings;

namespace SolvoSky.Easm.Application.Modules.SurfaceWatch;

/// <summary>
/// Table columns and KPI groups of SurfaceWatch › CertPulse (keys match catalog.column_definitions and the frontend
/// view spec): one row per HTTPS site with the certificate's SSL state, issuer, expiry date and days left. Days
/// left are counted at read time (India date), so the countdown is right every day, not only on scan days.
/// </summary>
public static class CertPulseColumns
{
    /// <summary>Columns this sub-module shows from its scan evidence.</summary>
    public static readonly IReadOnlySet<string> Columns = new HashSet<string>(StringComparer.Ordinal) { "ssl", "issuer", "expiration" };

    /// <summary>Summary groups behind its KPI cards and charts (certificate state, SSL protection, issuer).</summary>
    public static readonly IReadOnlySet<string> Groups = new HashSet<string>(StringComparer.Ordinal) { "certState", "sslState", "issuer" };

    public static void Fill(IDictionary<string, object?> data, FindingRawRow row, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(data);
        EvidenceColumns.Fill(data, row, Columns);
        data["daysLeft"] = data.TryGetValue("expiration", out var value)
            && value is string text
            && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expires)
                ? expires.DayNumber - today.DayNumber
                : null;
    }
}
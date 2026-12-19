using System.Globalization;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Modules.AssetScope;
using SolvoSky.Easm.Application.Modules.BrandGuard;
using SolvoSky.Easm.Application.Modules.InfraSight;
using SolvoSky.Easm.Application.Modules.MailShield;
using SolvoSky.Easm.Application.Modules.RepuTrac;
using SolvoSky.Easm.Application.Modules.SurfaceWatch;
using SolvoSky.Easm.Application.Modules.VulnIntel;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>
/// Turns stored findings into the column values of each module table (keys = catalog.column_definitions and the
/// frontend view specs). Dates are India dates (yyyy-MM-dd), like everywhere in the workspace.
/// </summary>
public static class FindingColumns
{
    public const int CriticalDays = 30;
    public const int WarningDays = 60;

    public static FindingRowDto Shape(FindingRawRow row, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new FindingRowDto(
            row.FindingId,
            row.Reference,
            row.Severity,
            row.Status,
            row.Title,
            row.Note,
            row.FirstSeenAt,
            row.LastSeenAt,
            row.Comments,
            Data(row, today));
    }

    public static IReadOnlyDictionary<string, object?> Data(FindingRawRow row, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(row);
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);
        switch (row.SubModuleCode)
        {
            // Each sub-module shapes its own columns (Modules/<Module>/…Columns.cs).
            case ScanModules.SubdomainMapper:
                SubdomainMapperColumns.Fill(data, row);
                break;

            case ScanModules.WhoisWatchGuard:
                WhoisWatchGuardColumns.Fill(data, row, today);
                break;

            case ScanModules.EmailSpoofing:
                EmailSpoofingColumns.Fill(data, row);
                break;

            case ScanModules.MailSecurity:
                MailSecurityColumns.Fill(data, row);
                break;

            case ScanModules.BimiRecords:
                BimiRecordsColumns.Fill(data, row);
                break;

            case ScanModules.TechStack:
                TechStackColumns.Fill(data, row);
                break;

            case ScanModules.HistoricIp:
                HistoricIpColumns.Fill(data, row);
                break;

            case ScanModules.HeaderHealth:
                HeaderHealthColumns.Fill(data, row);
                break;

            case ScanModules.CertPulse:
                CertPulseColumns.Fill(data, row, today);
                break;

            case ScanModules.OpenPorts:
                OpenPortsColumns.Fill(data, row);
                break;

            case ScanModules.SubdomainTakeover:
                SubdomainTakeoverColumns.Fill(data, row);
                break;

            case ScanModules.Waflyzer:
                WaflyzerColumns.Fill(data, row);
                break;

            case ScanModules.IpReputation:
                IpReputationColumns.Fill(data, row);
                break;

            case ScanModules.DomainReputation:
                DomainReputationColumns.Fill(data, row);
                break;

            case ScanModules.Vulnerabilities:
                VulnerabilitiesColumns.Fill(data, row);
                break;

            case ScanModules.LibraryScanner:
                LibraryScannerColumns.Fill(data, row);
                break;

            case ScanModules.AdminPortal:
                AdminPortalColumns.Fill(data, row);
                break;

            case ScanModules.AppMisconfig:
                AppMisconfigColumns.Fill(data, row);
                break;

            case ScanModules.DomainImpersonation:
                DomainImpersonationColumns.Fill(data, row);
                break;

            default:
                data["asset"] = row.AssetValue;
                data["note"] = row.Note ?? string.Empty;
                data["detected"] = IstDate(row.FirstSeenAt);
                break;
        }

        return data;
    }

    /// <summary>Whole days until expiry in India dates; 0 = expires today, negative = expired.</summary>
    public static int? RemainingDays(DateTimeOffset? expiresAt, DateOnly today) =>
        expiresAt is { } expires ? DateOnly.FromDateTime(expires.ToOffset(IstCalendar.Offset).DateTime).DayNumber - today.DayNumber : null;

    public static ExpiryBand Band(int? remainingDays) => remainingDays switch
    {
        null => ExpiryBand.Unknown,
        < CriticalDays => ExpiryBand.Critical,
        < WarningDays => ExpiryBand.Warning,
        _ => ExpiryBand.Healthy,
    };

    public static string BandLabel(ExpiryBand band) => band switch
    {
        ExpiryBand.Critical => "Critical (<30d)",
        ExpiryBand.Warning => "Warning (<60d)",
        ExpiryBand.Healthy => "Healthy",
        _ => "Unknown",
    };

    public static string PrivacyLabel(bool? enabled) => enabled switch
    {
        true => "Enabled",
        false => "Disabled",
        null => "Unknown",
    };

    /// <summary>
    /// First instant (UTC) whose India date is <paramref name="today"/> + <paramref name="days"/>: an expiry before it
    /// has fewer than <paramref name="days"/> remaining days. Used to filter expiry bands in SQL.
    /// </summary>
    public static DateTimeOffset DayStart(DateOnly today, int days) =>
        new DateTimeOffset(today.AddDays(days).ToDateTime(TimeOnly.MinValue), IstCalendar.Offset).ToUniversalTime();

    public static string IstDate(DateTimeOffset value) =>
        value.ToOffset(IstCalendar.Offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Table label of a status (the frontend shows "Accept Risk" / "False Positive").</summary>
    public static string StatusLabel(FindingStatus status) => status switch
    {
        FindingStatus.AcceptedRisk => "Accept Risk",
        FindingStatus.FalsePositive => "False Positive",
        _ => status.ToString(),
    };
}
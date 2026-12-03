using System.Globalization;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard;

/// <summary>WHOIS WatchGuard rules. Expiry bands: Critical &lt; 30 days (or expired), Warning (High) &lt; 60 days.</summary>
internal static class WhoisRules
{
    public const int CriticalDays = 30;
    public const int WarningDays = 60;

    /// <summary>A registrar or name-server change stays flagged this long after it was seen.</summary>
    public static readonly TimeSpan ChangeAlertPeriod = TimeSpan.FromDays(30);

    public static RuleResult Evaluate(WhoisRecord record, int? remainingDays, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (remainingDays is { } days)
        {
            if (days < 0)
            {
                return new RuleResult(FindingSeverity.Critical, string.Create(CultureInfo.InvariantCulture, $"Domain expired {-days} day(s) ago"));
            }

            if (days < CriticalDays)
            {
                return new RuleResult(FindingSeverity.Critical, string.Create(CultureInfo.InvariantCulture, $"Expires in {days} day(s)"));
            }
        }

        if (record.RegistrarChangedAt is { } registrarChanged && now - registrarChanged < ChangeAlertPeriod)
        {
            return new RuleResult(FindingSeverity.High, $"Registrar changed (was {record.PreviousRegistrar ?? "unknown"})");
        }

        if (record.NameServersChangedAt is { } nameServersChanged && now - nameServersChanged < ChangeAlertPeriod)
        {
            return new RuleResult(FindingSeverity.High, "Name servers changed");
        }

        if (remainingDays is < WarningDays)
        {
            return new RuleResult(FindingSeverity.High, string.Create(CultureInfo.InvariantCulture, $"Expires in {remainingDays} day(s)"));
        }

        // Only judged when the registry publishes status codes at all.
        if (record.StatusCodes.Count > 0 && !record.HasTransferLock)
        {
            return new RuleResult(FindingSeverity.Medium, "No transfer lock (clientTransferProhibited missing)");
        }

        if (record.PrivacyEnabled == false)
        {
            return new RuleResult(FindingSeverity.Low, "WHOIS privacy off: registrant details are public");
        }

        if (record.ExpiresAt is null)
        {
            return new RuleResult(FindingSeverity.Low, "Expiry date not published by the registry");
        }

        return new RuleResult(FindingSeverity.Low, null); // registration healthy: lowest level
    }

    /// <summary>The registry says the domain does not exist AND both resolvers say it has no name servers.</summary>
    public static RuleResult NotRegistered() => new(FindingSeverity.Critical, "Domain not found at the registry");
}
using System.Globalization;

using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Scanning.Rules;

/// <summary>Severity and the short note shown under the asset. The worst matching rule wins.</summary>
internal sealed record RuleResult(FindingSeverity Severity, string? Note);

/// <summary>
/// Subdomain Mapper rules (AssetScope plan, "Finding rules"). Each rule fires only on evidence we hold for the
/// asset (proven DNS, our own HTTP probe); nothing is inferred from a source's claim alone.
/// </summary>
internal static class SubdomainRules
{
    /// <summary>Name tokens that indicate admin, internal or non-production hosts.</summary>
    private static readonly HashSet<string> SensitiveTokens = new(StringComparer.Ordinal)
    {
        "admin", "administrator", "adm", "cpanel", "panel", "dev", "develop", "development", "staging", "stage", "stg",
        "test", "testing", "qa", "uat", "sandbox", "sbx", "preprod", "jenkins", "ci", "git", "gitlab", "jira",
        "confluence", "vpn", "internal", "intranet", "backup", "db", "database", "phpmyadmin", "grafana", "kibana",
        "prometheus", "debug", "old", "demo", "beta",
    };

    public static RuleResult Evaluate(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.DanglingCname && asset.CnameChain.Count > 0)
        {
            return new RuleResult(FindingSeverity.High, $"Possible takeover: CNAME points to {asset.CnameChain[^1]}, which does not exist");
        }

        // A wildcard match may not be a separate host: never raise it above Info.
        if (asset.IsWildcard)
        {
            return new RuleResult(FindingSeverity.Info, "Resolves through wildcard DNS");
        }

        var reachable = asset.HttpStatus is not null || asset.HttpsStatus is not null;
        if (reachable && IsSensitiveName(asset.Value, asset.RootDomain))
        {
            return new RuleResult(FindingSeverity.Medium, "Non-production / admin host exposed");
        }

        if (asset.HttpsRedirect == false && asset.HttpStatus is >= 200 and < 400)
        {
            return new RuleResult(FindingSeverity.Medium, asset.HttpsStatus is null ? "Served over HTTP only" : "No HTTPS redirect");
        }

        if (asset.HasNonPublicAddress)
        {
            return new RuleResult(FindingSeverity.Low, "Internal address published in DNS");
        }

        if (asset.State == AssetState.New)
        {
            return new RuleResult(FindingSeverity.Info, "New subdomain");
        }

        return new RuleResult(FindingSeverity.Info, null);
    }

    /// <summary>
    /// True when a label left of the root domain, split on '-', is a sensitive token (or a token followed by
    /// digits, e.g. dev2). "contest" or "latest" do not match "test": whole tokens only.
    /// </summary>
    internal static bool IsSensitiveName(string name, string rootDomain)
    {
        if (name.Length <= rootDomain.Length + 1)
        {
            return false;
        }

        var prefix = name[..^(rootDomain.Length + 1)];
        foreach (var label in prefix.Split('.'))
        {
            foreach (var token in label.Split('-', StringSplitOptions.RemoveEmptyEntries))
            {
                var core = token.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                if (SensitiveTokens.Contains(token) || (core.Length > 0 && core.Length < token.Length && SensitiveTokens.Contains(core)))
                {
                    return true;
                }
            }
        }

        return false;
    }
}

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
            return new RuleResult(FindingSeverity.Info, "Expiry date not published by the registry");
        }

        return new RuleResult(FindingSeverity.Info, null);
    }

    /// <summary>The registry says the domain does not exist AND both resolvers say it has no name servers.</summary>
    public static RuleResult NotRegistered() => new(FindingSeverity.Critical, "Domain not found at the registry");
}

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper;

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

        // A wildcard match may not be a separate host: never raise it above Low.
        if (asset.IsWildcard)
        {
            return new RuleResult(FindingSeverity.Low, "Resolves through wildcard DNS");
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
            return new RuleResult(FindingSeverity.Low, "New subdomain");
        }

        return new RuleResult(FindingSeverity.Low, null); // exposed host, nothing wrong found: lowest level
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
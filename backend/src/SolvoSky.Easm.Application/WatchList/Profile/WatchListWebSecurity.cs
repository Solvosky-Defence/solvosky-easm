using System.Text.Json;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.WatchList.Profile;

/// <summary>An open Surface Intelligence result on a host under the asset, with its stored evidence (JSON).</summary>
public sealed record WatchListWebCheckRow(string SubModuleCode, string AssetValue, FindingSeverity Severity, string? Evidence);

public sealed record WebCertificateDto(string State, string? Issuer, DateTimeOffset? ExpiresAt, int? DaysRemaining, string? Protection);

public sealed record WebFirewallDto(string State, string? Vendor, string? Blocking);

public sealed record WebHeadersDto(bool Checked, string? Grade, IReadOnlyList<string> Missing, IReadOnlyList<string> Weak);

public sealed record WebHttpsDto(string State, int? HttpsStatus, bool? Redirect);

public sealed record WebAvailabilityDto(string State, int? HttpStatus, int? HttpsStatus, DateTimeOffset? CheckedAt);

public sealed record WebAdminDto(int Total, int Open, IReadOnlyList<string> Portals);

/// <summary>Web Security tab: certificate, firewall, security headers, HTTPS, availability and exposed admin pages.</summary>
public sealed record WatchListWebSecurityDto(
    WebCertificateDto Certificate,
    WebFirewallDto Firewall,
    WebHeadersDto Headers,
    WebHttpsDto Https,
    WebAvailabilityDto Availability,
    WebAdminDto Admin);

/// <summary>
/// Builds the Web Security tab (pure, unit-tested) from what the scans saw on the asset's own site (the host probe
/// and the open results of the certificate, firewall and header checks) and the admin pages found on any host under
/// it. Nothing is guessed: a check that has not run says "Not checked".
/// </summary>
public static class WatchListWebSecurity
{
    public const string NotChecked = "Not checked";
    public const int ExpiringDays = 30;
    public const int MaxPortalsListed = 5;

    private const string OpenWithoutLogin = "Open without login";

    public static WatchListWebSecurityDto Build(string site, WatchListHostDto? host, IReadOnlyList<WatchListWebCheckRow> rows, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var onSite = rows.Where(r => string.Equals(r.AssetValue, site, StringComparison.Ordinal)).ToList();
        return new WatchListWebSecurityDto(
            Certificate(host, onSite.FirstOrDefault(r => r.SubModuleCode == ScanModules.CertPulse), now),
            Firewall(onSite.FirstOrDefault(r => r.SubModuleCode == ScanModules.Waflyzer)),
            Headers(onSite.Where(r => r.SubModuleCode == ScanModules.HeaderHealth).ToList()),
            Https(host),
            Availability(host),
            Admin(rows.Where(r => r.SubModuleCode == ScanModules.AdminPortal).ToList()));
    }

    private static WebCertificateDto Certificate(WatchListHostDto? host, WatchListWebCheckRow? check, DateTimeOffset now)
    {
        var expires = host?.TlsExpiresAt;
        int? days = expires is { } end ? (int)Math.Floor((end - now).TotalDays) : null;
        var issuer = host?.TlsIssuer ?? Facet(check?.Evidence, "issuer");
        var state = Facet(check?.Evidence, "certState")
            ?? (days is null ? NotChecked : days < 0 ? "Expired" : days <= ExpiringDays ? "Expiring" : "Valid");
        return new WebCertificateDto(state, issuer, expires, days, Facet(check?.Evidence, "sslState"));
    }

    private static WebFirewallDto Firewall(WatchListWebCheckRow? check)
    {
        if (check is null)
        {
            return new WebFirewallDto(NotChecked, null, null);
        }

        var vendor = Facet(check.Evidence, "vendor");
        return new WebFirewallDto(
            Facet(check.Evidence, "waf") ?? NotChecked,
            vendor is null or "None" ? null : vendor,
            Facet(check.Evidence, "blocking"));
    }

    private static WebHeadersDto Headers(IReadOnlyList<WatchListWebCheckRow> checks)
    {
        if (checks.Count == 0)
        {
            return new WebHeadersDto(false, null, [], []);
        }

        var issues = checks
            .Select(c => (Check: Facet(c.Evidence, "check"), Name: CardName(c.Evidence)))
            .Where(i => i.Name is not null)
            .ToList();
        List<string> Named(string check) => issues.Where(i => i.Check == check).Select(i => i.Name!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var grade = checks.Select(c => Text(c.Evidence, "grade")).FirstOrDefault(g => g is not null);
        return new WebHeadersDto(true, grade, Named("Missing"), Named("Weak"));
    }

    private static WebHttpsDto Https(WatchListHostDto? host)
    {
        if (host?.ProbedAt is null)
        {
            return new WebHttpsDto(NotChecked, null, null);
        }

        return new WebHttpsDto(host.HttpsStatus is null ? "Not available" : "Enabled", host.HttpsStatus, host.HttpsRedirect);
    }

    private static WebAvailabilityDto Availability(WatchListHostDto? host)
    {
        if (host?.ProbedAt is null)
        {
            return new WebAvailabilityDto(NotChecked, null, null, null);
        }

        var status = host.HttpsStatus ?? host.HttpStatus;
        var state = status switch
        {
            null => "Unreachable",
            >= 500 => "Server error",
            _ => "Reachable",
        };
        return new WebAvailabilityDto(state, host.HttpStatus, host.HttpsStatus, host.ProbedAt);
    }

    private static WebAdminDto Admin(IReadOnlyList<WatchListWebCheckRow> checks)
    {
        var portals = checks
            .Select(c => Facet(c.Evidence, "portal"))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Take(MaxPortalsListed)
            .ToList();
        var open = checks.Count(c => Facet(c.Evidence, "access") == OpenWithoutLogin);
        return new WebAdminDto(checks.Count, open, portals);
    }

    /// <summary>First value of a facet in the stored evidence ({"facets": {"waf": ["Detected"]}}), or null.</summary>
    public static string? Facet(string? evidence, string key) =>
        Read(evidence, root =>
            root.TryGetProperty("facets", out var facets) && facets.ValueKind == JsonValueKind.Object
            && facets.TryGetProperty(key, out var values) && values.ValueKind == JsonValueKind.Array
            && values.GetArrayLength() > 0 && values[0].ValueKind == JsonValueKind.String
                ? values[0].GetString()
                : null);

    /// <summary>Name on the first evidence card ("Content-Security-Policy"), or null.</summary>
    public static string? CardName(string? evidence) =>
        Read(evidence, root =>
            root.TryGetProperty("checks", out var cards) && cards.ValueKind == JsonValueKind.Array && cards.GetArrayLength() > 0
            && cards[0].ValueKind == JsonValueKind.Object && cards[0].TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null);

    private static string? Text(string? evidence, string key) =>
        Read(evidence, root => root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null);

    private static string? Read(string? evidence, Func<JsonElement, string?> read)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(evidence, new JsonDocumentOptions { MaxDepth = 16 });
            var value = document.RootElement.ValueKind == JsonValueKind.Object ? read(document.RootElement) : null;
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Web Security tab of one asset; another organisation's asset is 404.</summary>
public sealed class GetWatchListWebSecurityHandler(WatchListAssetLoader loader, IWatchListProfileQueries profile, IClock clock)
{
    public async Task<WatchListWebSecurityDto> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var (_, target) = await loader.LoadAsync(id, cancellationToken);
        var isName = WatchListFootprint.IsName(target.Type);
        var host = isName ? await profile.GetHostAsync(target.Value, cancellationToken) : null;
        IReadOnlyList<WatchListWebCheckRow> rows = isName ? await profile.ListWebChecksAsync(target, cancellationToken) : [];
        return WatchListWebSecurity.Build(target.Value, host, rows, clock.UtcNow);
    }
}
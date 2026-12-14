using System.ComponentModel.DataAnnotations;
using System.Net;

namespace SolvoSky.Easm.Api.Configuration;

// Strongly typed settings (docs/foundation/03-configuration-and-secrets.md).
// All are validated at startup: the API refuses to start with missing or unsafe configuration.

/// <summary>Section <c>App</c>.</summary>
public sealed class AppSettings
{
    public const string SectionName = "App";

    [Required]
    [Url]
    public string PublicBaseUrl { get; set; } = string.Empty;

    [Required]
    public string DefaultTimeZone { get; set; } = "Asia/Kolkata";

    public static bool HasKnownTimeZone(AppSettings settings) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(settings.DefaultTimeZone, out _);
}

/// <summary>Section <c>ConnectionStrings</c>. Values are secrets: user-secrets locally, secret store in production.</summary>
public sealed class ConnectionStringSettings
{
    public const string SectionName = "ConnectionStrings";

    [Required(ErrorMessage = "ConnectionStrings:Postgres is required. Set it with 'dotnet user-secrets' (see docs/setup.md).")]
    public string Postgres { get; set; } = string.Empty;

    /// <summary>Optional in Development (in-process cache only); required in Staging and Production.</summary>
    public string? Redis { get; set; }
}

/// <summary>Section <c>Cors</c> (docs/foundation/08).</summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    /// <summary>Exact origins, e.g. <c>https://app.solvosky.com</c>. No wildcards, no paths.</summary>
    public string[] AllowedOrigins { get; set; } = [];

    public static bool IsValid(CorsSettings settings) => settings.AllowedOrigins.All(IsValidOrigin);

    private static bool IsValidOrigin(string origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || origin.Contains('*') || origin.EndsWith('/'))
        {
            return false;
        }

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            || uri.PathAndQuery != "/"
            || uri.Fragment.Length > 0
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        // http is only acceptable for local development (localhost / loopback).
        return uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
    }
}

/// <summary>Section <c>ForwardedHeaders</c>: reverse proxies whose X-Forwarded-* headers are trusted.</summary>
public sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    public string[] KnownProxies { get; set; } = [];

    /// <summary>
    /// Private networks (CIDR, e.g. 10.0.0.0/8) of a hosting platform's load balancer whose addresses change, such
    /// as Render. Only private ranges are accepted: a public range here would let anyone forge their client address.
    /// </summary>
    public string[] KnownNetworks { get; set; } = [];

    private static readonly IPNetwork[] PrivateRanges =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("fc00::/7"),
    ];

    public static bool IsValid(ForwardedHeadersSettings settings) =>
        settings.KnownProxies.All(p => IPAddress.TryParse(p, out _)) && settings.KnownNetworks.All(IsPrivateNetwork);

    /// <summary>A valid CIDR that lies completely inside a private range.</summary>
    public static bool IsPrivateNetwork(string value) =>
        IPNetwork.TryParse(value, out var network) &&
        PrivateRanges.Any(range => range.BaseAddress.AddressFamily == network.BaseAddress.AddressFamily &&
                                   network.PrefixLength >= range.PrefixLength &&
                                   range.Contains(network.BaseAddress));
}

/// <summary>Section <c>RateLimiting</c> (docs/foundation/09). Defaults match the foundation document.</summary>
public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>Safety net for every request, per client IP.</summary>
    public FixedWindowSettings Global { get; set; } = new() { PermitLimit = 600, WindowSeconds = 60 };

    /// <summary>Sign-in, MFA, password reset – per client IP (refresh and sign-out use <see cref="Api"/>).</summary>
    public FixedWindowSettings Auth { get; set; } = new() { PermitLimit = 5, WindowSeconds = 60 };

    /// <summary>Normal authenticated API calls – per user (or IP when anonymous).</summary>
    public TokenBucketSettings Api { get; set; } = new() { TokenLimit = 30, TokensPerPeriod = 2, ReplenishmentPeriodSeconds = 1 };

    /// <summary>Report generation and CSV/PDF exports – per user.</summary>
    public FixedWindowSettings Export { get; set; } = new() { PermitLimit = 10, WindowSeconds = 60 };

    /// <summary>Scan start – per user (Super Admin).</summary>
    public FixedWindowSettings Scan { get; set; } = new() { PermitLimit = 30, WindowSeconds = 3600 };

    /// <summary>Readiness check (/health/ready, database + Redis) – per client IP. Liveness is not limited.</summary>
    public FixedWindowSettings Health { get; set; } = new() { PermitLimit = 30, WindowSeconds = 60 };

    public static bool IsValid(RateLimitingSettings s) =>
        s.Global.IsValid() && s.Auth.IsValid() && s.Api.IsValid() && s.Export.IsValid() && s.Scan.IsValid() && s.Health.IsValid();
}

public sealed class FixedWindowSettings
{
    public int PermitLimit { get; set; }

    public int WindowSeconds { get; set; }

    public bool IsValid() => PermitLimit is > 0 and <= 1_000_000 && WindowSeconds is > 0 and <= 86_400;
}

public sealed class TokenBucketSettings
{
    /// <summary>Maximum burst.</summary>
    public int TokenLimit { get; set; }

    public int TokensPerPeriod { get; set; }

    public int ReplenishmentPeriodSeconds { get; set; }

    public bool IsValid() =>
        TokenLimit is > 0 and <= 1_000_000
        && TokensPerPeriod is > 0 and <= 1_000_000
        && ReplenishmentPeriodSeconds is > 0 and <= 3_600;
}
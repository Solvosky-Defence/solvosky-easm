using System.Security.Claims;

namespace SolvoSky.Easm.Api.Common;

internal static class ApiLimits
{
    /// <summary>Default maximum request body. File-upload endpoints raise it explicitly (SEC-IO-06).</summary>
    public const long MaxRequestBodyBytes = 1 * 1024 * 1024;
}

internal static class CorsPolicies
{
    public const string Frontend = "Frontend";
}

internal static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Api = "api";
    public const string Export = "export";
    public const string Scan = "scan";
    public const string Health = "health";
}

/// <summary>
/// Marks sign-in endpoints: they use the strict per-IP "auth" limit instead of the per-user "api" limit
/// (SEC-AUTH-03, docs/foundation/09).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class AuthRateLimitAttribute : Attribute
{
}

/// <summary>
/// Marks session upkeep inside the sign-in controller (refresh, sign-out, current session): it uses the normal "api"
/// limit, so failed sign-ins of others behind the same address never end signed-in users' sessions (security audit
/// 2026-12-14, X-cd5a5a3e99).
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class SessionRateLimitAttribute : Attribute
{
}

/// <summary>Marks export endpoints (CSV, reports): they use the per-user "export" window instead of "api".</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class ExportRateLimitAttribute : Attribute
{
}

/// <summary>Marks endpoints that start scans: they use the per-user "scan" window instead of "api".</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class ScanRateLimitAttribute : Attribute
{
}

internal static class HttpContextExtensions
{
    /// <summary>Client IP after ForwardedHeaders processing (only trusted proxies are honoured).</summary>
    public static string GetClientIp(this HttpContext http) =>
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    /// <summary>Partition key for per-user limits: the user ID when signed in, otherwise the client IP.</summary>
    public static string GetRateLimitIdentity(this HttpContext http)
    {
        var userId = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? http.User.FindFirst("sub")?.Value;
        return userId is null ? $"ip:{http.GetClientIp()}" : $"user:{userId}";
    }

    public static bool IsHealthCheck(this HttpContext http) => http.Request.Path.StartsWithSegments("/health");
}
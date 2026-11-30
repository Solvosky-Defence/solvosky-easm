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
}

/// <summary>
/// Marks sign-in endpoints: they use the strict per-IP "auth" limit instead of the per-user "api" limit
/// (SEC-AUTH-03, docs/foundation/09).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class AuthRateLimitAttribute : Attribute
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
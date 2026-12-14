using System.Globalization;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Configuration;
using SolvoSky.Easm.Api.ErrorHandling;

namespace SolvoSky.Easm.Api.Extensions;

/// <summary>
/// API rate limiting (docs/foundation/09, SRS NFR-SEC-04). Limits come from configuration section
/// <c>RateLimiting</c>. The liveness check is exempt; the readiness check (database and Redis) has its own small
/// per-IP window. Rejections return 429 Problem Details with Retry-After.
/// Counters are in memory per API instance; move to Redis when the API is scaled out (ADR).
/// </summary>
internal static class RateLimitingExtensions
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitingSettings>>((options, settings) => Configure(options, settings.Value));

        return services;
    }

    private static void Configure(RateLimiterOptions options, RateLimitingSettings settings)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Safety net for every request, partitioned by client IP. Health checks have their own limits (below).
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            http.IsHealthCheck()
                ? RateLimitPartition.GetNoLimiter("health")
                : RateLimitPartition.GetFixedWindowLimiter($"global:{http.GetClientIp()}", _ => FixedWindow(settings.Global)));

        // Readiness opens a database connection and a Redis round trip: never unlimited (security audit X-f20bbed451).
        options.AddPolicy(RateLimitPolicies.Health, http =>
            RateLimitPartition.GetFixedWindowLimiter($"health:{http.GetClientIp()}", _ => FixedWindow(settings.Health)));

        options.AddPolicy(RateLimitPolicies.Auth, http =>
            RateLimitPartition.GetFixedWindowLimiter($"auth:{http.GetClientIp()}", _ => FixedWindow(settings.Auth)));

        // All controllers use this policy; sign-in endpoints ([AuthRateLimit]) get the strict per-IP auth window,
        // exports ([ExportRateLimit]) and scan starts ([ScanRateLimit]) their own per-user windows.
        options.AddPolicy(RateLimitPolicies.Api, http =>
        {
            var metadata = http.GetEndpoint()?.Metadata;
            if (metadata?.GetMetadata<SessionRateLimitAttribute>() is not null)
            {
                return RateLimitPartition.GetTokenBucketLimiter($"api:{http.GetRateLimitIdentity()}", _ => TokenBucket(settings.Api));
            }

            if (metadata?.GetMetadata<AuthRateLimitAttribute>() is not null)
            {
                return RateLimitPartition.GetFixedWindowLimiter($"auth:{http.GetClientIp()}", _ => FixedWindow(settings.Auth));
            }

            if (metadata?.GetMetadata<ExportRateLimitAttribute>() is not null)
            {
                return RateLimitPartition.GetFixedWindowLimiter($"export:{http.GetRateLimitIdentity()}", _ => FixedWindow(settings.Export));
            }

            if (metadata?.GetMetadata<ScanRateLimitAttribute>() is not null)
            {
                return RateLimitPartition.GetFixedWindowLimiter($"scan:{http.GetRateLimitIdentity()}", _ => FixedWindow(settings.Scan));
            }

            return RateLimitPartition.GetTokenBucketLimiter($"api:{http.GetRateLimitIdentity()}", _ => TokenBucket(settings.Api));
        });

        options.AddPolicy(RateLimitPolicies.Export, http =>
            RateLimitPartition.GetFixedWindowLimiter($"export:{http.GetRateLimitIdentity()}", _ => FixedWindow(settings.Export)));

        options.AddPolicy(RateLimitPolicies.Scan, http =>
            RateLimitPartition.GetFixedWindowLimiter($"scan:{http.GetRateLimitIdentity()}", _ => FixedWindow(settings.Scan)));

        options.OnRejected = OnRejectedAsync;
    }

    private static FixedWindowRateLimiterOptions FixedWindow(FixedWindowSettings settings) => new()
    {
        PermitLimit = settings.PermitLimit,
        Window = TimeSpan.FromSeconds(settings.WindowSeconds),
        QueueLimit = 0,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        AutoReplenishment = true,
    };

    private static TokenBucketRateLimiterOptions TokenBucket(TokenBucketSettings settings) => new()
    {
        TokenLimit = settings.TokenLimit,
        TokensPerPeriod = settings.TokensPerPeriod,
        ReplenishmentPeriod = TimeSpan.FromSeconds(settings.ReplenishmentPeriodSeconds),
        QueueLimit = 0,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        AutoReplenishment = true,
    };

    private static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;

        int? retryAfterSeconds = null;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            http.Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString(CultureInfo.InvariantCulture);
        }

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        var logger = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SolvoSky.Easm.Api.RateLimiting");
        logger.LogWarning("Rate limit exceeded for {RequestMethod} {RequestPath}", http.Request.Method, http.Request.Path.Value);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too many requests",
            Detail = retryAfterSeconds is { } seconds ? $"Try again in {seconds} seconds." : "Try again later.",
            Type = ProblemCodes.TypeUri(ProblemCodes.RateLimited),
        };
        problem.Extensions["code"] = ProblemCodes.RateLimited;

        var problemDetails = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem });
    }
}
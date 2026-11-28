using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

using Asp.Versioning;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Configuration;
using SolvoSky.Easm.Api.ErrorHandling;
using SolvoSky.Easm.Api.Validation;

namespace SolvoSky.Easm.Api.Extensions;

internal static class ServiceCollectionExtensions
{
    /// <summary>Binds and validates all settings at startup (docs/foundation/03).</summary>
    public static IServiceCollection AddApiSettings(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddOptions<AppSettings>()
            .BindConfiguration(AppSettings.SectionName)
            .ValidateDataAnnotations()
            .Validate(AppSettings.HasKnownTimeZone, "App:DefaultTimeZone is not a known time zone.")
            .ValidateOnStart();

        services.AddOptions<ConnectionStringSettings>()
            .BindConfiguration(ConnectionStringSettings.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                s => !(environment.IsStaging() || environment.IsProduction()) || !string.IsNullOrWhiteSpace(s.Redis),
                "ConnectionStrings:Redis is required in Staging and Production.")
            .ValidateOnStart();

        services.AddOptions<CorsSettings>()
            .BindConfiguration(CorsSettings.SectionName)
            .Validate(CorsSettings.IsValid, "Cors:AllowedOrigins must be exact origins (scheme://host[:port]) without paths or wildcards; http is allowed only for localhost.")
            .ValidateOnStart();

        services.AddOptions<ForwardedHeadersSettings>()
            .BindConfiguration(ForwardedHeadersSettings.SectionName)
            .Validate(ForwardedHeadersSettings.IsValid, "ForwardedHeaders:KnownProxies must contain IP addresses only.")
            .ValidateOnStart();

        services.AddOptions<RateLimitingSettings>()
            .BindConfiguration(RateLimitingSettings.SectionName)
            .Validate(RateLimitingSettings.IsValid, "RateLimiting contains a limit or window outside the allowed range.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>Problem Details for every error (docs/foundation/05).</summary>
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;

            problem.Instance ??= context.HttpContext.Request.Path;
            problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

            if (!problem.Extensions.ContainsKey("code"))
            {
                var code = ProblemCodes.FromStatus(status);
                problem.Extensions["code"] = code;
                problem.Type ??= ProblemCodes.TypeUri(code);
            }
        });

        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }

    /// <summary>Controllers, JSON conventions and validation (docs/foundation/06, 07).</summary>
    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services
            .AddControllers(options =>
            {
                options.Filters.Add<ValidationFilter>();
                options.ReturnHttpNotAcceptable = true;
            })
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                // Model-binding errors (malformed JSON, wrong types). Generic messages: never echo the input.
                var errors = context.ModelState
                    .Where(entry => entry.Value is { Errors.Count: > 0 })
                    .ToDictionary(
                        entry => ProblemCodes.ToFieldName(entry.Key),
                        _ => new[] { "The value is missing or invalid." },
                        StringComparer.Ordinal);

                var problem = new HttpValidationProblemDetails(errors)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed",
                    Detail = "One or more fields are invalid.",
                    Type = ProblemCodes.TypeUri(ProblemCodes.ValidationFailed),
                    Instance = context.HttpContext.Request.Path,
                };
                problem.Extensions["code"] = ProblemCodes.ValidationFailed;
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            });

        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

        return services;
    }

    /// <summary>URL-segment API versioning (/api/v1/…) and OpenAPI document (docs/foundation/06).</summary>
    public static IServiceCollection AddApiVersioningAndDocs(this IServiceCollection services)
    {
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = false;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddOpenApi("v1");

        return services;
    }

    /// <summary>Authentication/authorization services, CORS, HSTS and forwarded headers (docs/foundation/08).</summary>
    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        // Schemes (JWT + refresh cookie) and the "authenticated by default" fallback policy are added in Phase B.
        services.AddAuthentication();
        services.AddAuthorization();

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<CorsSettings>>((options, settings) => options.AddPolicy(CorsPolicies.Frontend, policy => policy
                .WithOrigins(settings.Value.AllowedOrigins)
                .AllowCredentials()
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .WithHeaders("Content-Type", "Authorization", "X-Organization-Id", "X-Correlation-Id")
                .WithExposedHeaders("X-Correlation-Id", "Retry-After", "Location", "Content-Disposition")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
        });

        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersSettings>>((options, settings) =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;
                foreach (var proxy in settings.Value.KnownProxies)
                {
                    options.KnownProxies.Add(IPAddress.Parse(proxy));
                }
            });

        return services;
    }

    /// <summary>Liveness and readiness checks (docs/foundation/10).</summary>
    public static IServiceCollection AddApiHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        var checks = services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: [HealthTags.Live])
            .AddNpgSql(
                sp => sp.GetRequiredService<IOptions<ConnectionStringSettings>>().Value.Postgres,
                name: "postgres",
                failureStatus: HealthStatus.Unhealthy,
                tags: [HealthTags.Ready],
                timeout: TimeSpan.FromSeconds(5));

        // Redis outage degrades (cache falls back to memory) but does not stop the API.
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
        {
            checks.AddRedis(
                redis,
                name: "redis",
                failureStatus: HealthStatus.Degraded,
                tags: [HealthTags.Ready],
                timeout: TimeSpan.FromSeconds(5));
        }

        return services;
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.MaxDepth = 32;
        options.Converters.Add(new JsonStringEnumConverter());
    }
}

internal static class HealthTags
{
    public const string Live = "live";
    public const string Ready = "ready";
}
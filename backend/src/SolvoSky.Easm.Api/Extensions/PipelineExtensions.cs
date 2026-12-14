using Microsoft.AspNetCore.Diagnostics.HealthChecks;


using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Health;
using SolvoSky.Easm.Api.Middleware;

namespace SolvoSky.Easm.Api.Extensions;

internal static class PipelineExtensions
{
    /// <summary>
    /// Middleware order matters for security (docs/foundation/05, 08, 09):
    /// forwarded headers → frontend proxy client IP → correlation ID → security headers → request log → errors → HSTS/HTTPS →
    /// routing → CORS → authentication → rate limiting → authorization → endpoints.
    /// </summary>
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<FrontendProxyClientIpMiddleware>();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseApiRequestLogging();

        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        if (app.Environment.IsDevelopment())
        {
            // Static Swagger UI files: before authentication so the page itself loads; API calls still need a token.
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "SolvoSky EASM API v1");
                options.RoutePrefix = "swagger";
                options.DocumentTitle = "SolvoSky EASM API";
                options.DisplayRequestDuration();
                options.EnableTryItOutByDefault();
            });
        }

        app.UseRouting();
        app.UseCors(CorsPolicies.Frontend);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();

        MapEndpoints(app);

        return app;
    }

    private static void MapEndpoints(WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            // API documentation and Swagger UI are never exposed in Staging/Production.
            // OpenAPI document: /openapi/v1.json (Microsoft.AspNetCore.OpenApi). Swagger UI: /swagger.
            app.MapOpenApi().AllowAnonymous();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthTags.Live),
        }).DisableRateLimiting().AllowAnonymous();

        var ready = new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthTags.Ready),
        };
        if (app.Environment.IsDevelopment())
        {
            ready.ResponseWriter = HealthResponseWriter.WriteDetailedAsync;
        }

        app.MapHealthChecks("/health/ready", ready).RequireRateLimiting(RateLimitPolicies.Health).AllowAnonymous();

        app.MapControllers().RequireRateLimiting(RateLimitPolicies.Api);
    }
}
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

using Scalar.AspNetCore;

using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Health;
using SolvoSky.Easm.Api.Middleware;

namespace SolvoSky.Easm.Api.Extensions;

internal static class PipelineExtensions
{
    /// <summary>
    /// Middleware order matters for security (docs/foundation/05, 08, 09):
    /// forwarded headers → correlation ID → security headers → request log → errors → HSTS/HTTPS →
    /// routing → CORS → authentication → rate limiting → authorization → endpoints.
    /// </summary>
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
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
            // API documentation is never exposed in Staging/Production.
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthTags.Live),
        }).DisableRateLimiting();

        var ready = new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthTags.Ready),
        };
        if (app.Environment.IsDevelopment())
        {
            ready.ResponseWriter = HealthResponseWriter.WriteDetailedAsync;
        }

        app.MapHealthChecks("/health/ready", ready).DisableRateLimiting();

        app.MapControllers().RequireRateLimiting(RateLimitPolicies.Api);
    }
}
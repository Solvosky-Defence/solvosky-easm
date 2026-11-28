using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SolvoSky.Easm.Api.Health;

/// <summary>Detailed health JSON – used in Development only (docs/foundation/10). Other environments return plain status.</summary>
internal static class HealthResponseWriter
{
    public static Task WriteDetailedAsync(HttpContext context, HealthReport report)
    {
        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 1),
                description = entry.Value.Description,
            }),
        };

        return context.Response.WriteAsJsonAsync(payload);
    }
}
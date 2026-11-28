using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

using SolvoSky.Easm.Api.Common;

namespace SolvoSky.Easm.Api.Extensions;

/// <summary>Serilog setup (docs/foundation/04-logging-and-correlation.md).</summary>
internal static class LoggingExtensions
{
    private const string DevelopmentTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {SourceContext}: {Message:lj}{NewLine}{Exception}";

    public static WebApplicationBuilder AddApiLogging(this WebApplicationBuilder builder)
    {
        var environmentName = builder.Environment.EnvironmentName;
        var isDevelopment = builder.Environment.IsDevelopment();

        builder.Services.AddSerilog((services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithProperty("Application", "Api")
                .Enrich.WithProperty("Environment", environmentName)
                .Destructure.ToMaximumDepth(4)
                .Destructure.ToMaximumStringLength(1024)
                .Destructure.ToMaximumCollectionCount(20);

            if (isDevelopment)
            {
                configuration
                    .WriteTo.Console(outputTemplate: DevelopmentTemplate)
                    .WriteTo.File(
                        "logs/api-.log",
                        rollingInterval: RollingInterval.Day,
                        retainedFileCountLimit: 7,
                        outputTemplate: DevelopmentTemplate);
            }
            else
            {
                // Structured JSON (CLEF) for the central log platform.
                configuration.WriteTo.Console(new CompactJsonFormatter());
            }
        });

        return builder;
    }

    /// <summary>One log line per request: method, path, status, duration, correlation, user and organisation IDs.</summary>
    public static IApplicationBuilder UseApiRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms";

            options.GetLevel = (http, _, exception) =>
                exception is not null || http.Response.StatusCode >= StatusCodes.Status500InternalServerError
                    ? LogEventLevel.Error
                    : http.IsHealthCheck() ? LogEventLevel.Debug : LogEventLevel.Information;

            // IDs only – never emails, tokens or bodies.
            options.EnrichDiagnosticContext = (diagnostics, http) =>
            {
                if (http.User.FindFirst("sub")?.Value is { } userId)
                {
                    diagnostics.Set("UserId", userId);
                }

                if (http.User.FindFirst("org_id")?.Value is { } organizationId)
                {
                    diagnostics.Set("OrganizationId", organizationId);
                }
            };
        });
}
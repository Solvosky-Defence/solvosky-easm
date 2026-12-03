using Serilog;
using Serilog.Formatting.Compact;

using SolvoSky.Easm.Application;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Infrastructure;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Worker.Scanning;

// Background processing host: scans, schedules and report generation run here, never inside API requests
// (ADR 0001, SRS FR-SCN-02). Scans use the PostgreSQL scan queue (scanning.scans, FOR UPDATE SKIP LOCKED);
// see docs/scanning.md.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    var environmentName = builder.Environment.EnvironmentName;
    var isDevelopment = builder.Environment.IsDevelopment();
    var contentRoot = builder.Environment.ContentRootPath;

    builder.Services.AddSerilog((services, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithProperty("Application", "Worker")
            .Enrich.WithProperty("Environment", environmentName);

        if (isDevelopment)
        {
            const string template = "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";
            configuration
                .WriteTo.Console(outputTemplate: template)
                .WriteTo.File(
                    Path.Combine(contentRoot, "logs", "worker-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 7,
                    outputTemplate: template);
        }
        else
        {
            configuration.WriteTo.Console(new CompactJsonFormatter());
        }
    });

    // Each job scope works on exactly one organisation, set by the job before any tenant-owned query.
    // Registered before AddInfrastructure, which only adds its "no organisation" default when none exists.
    builder.Services.AddScoped<JobOrganizationContext>();
    builder.Services.AddScoped<ICurrentOrganization>(sp => sp.GetRequiredService<JobOrganizationContext>());

    builder.Services.Configure<ScanningOptions>(builder.Configuration.GetSection(ScanningOptions.SectionName));

    builder.Services
        .AddApplication()
        .AddInfrastructure(builder.Configuration, environmentName)
        .AddScanEngine();

    builder.Services.AddHostedService<ScanProcessingService>();
    builder.Services.AddHostedService<AutoScanService>();
    builder.Services.AddHostedService<HistoryRetentionService>();
    builder.Services.AddHostedService<IpGeolocationService>();

    var host = builder.Build();
    await host.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "SolvoSky EASM Worker terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
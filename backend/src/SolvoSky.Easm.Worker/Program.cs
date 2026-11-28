using Serilog;
using Serilog.Formatting.Compact;
using SolvoSky.Easm.Application;
using SolvoSky.Easm.Infrastructure;

// Background processing host: scans, schedules and report generation run here, never inside API requests
// (ADR 0001, SRS FR-SCN-02). Hangfire and the scan orchestration are added in Phase E.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    var environmentName = builder.Environment.EnvironmentName;
    var isDevelopment = builder.Environment.IsDevelopment();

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
            configuration.WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");
        }
        else
        {
            configuration.WriteTo.Console(new CompactJsonFormatter());
        }
    });

    builder.Services
        .AddApplication()
        .AddInfrastructure(builder.Configuration, environmentName);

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

using Serilog;

using SolvoSky.Easm.Api.Commands;
using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Extensions;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application;
using SolvoSky.Easm.Infrastructure;

// Minimal console logger for startup failures; replaced by the configured logger once the host is built.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.WebHost.ConfigureKestrel(kestrel =>
    {
        kestrel.AddServerHeader = false;
        kestrel.Limits.MaxRequestBodySize = ApiLimits.MaxRequestBodyBytes;
    });

    builder.AddApiLogging();

    builder.Services
        .AddApiSettings(builder.Environment)
        .AddApplication()
        .AddAdminPanel()
        .AddWorkspace()
        .AddApiAuthentication() // before Infrastructure: replaces its anonymous ICurrentUser/ICurrentOrganization
        .AddInfrastructure(builder.Configuration, builder.Environment.EnvironmentName)
        .AddEmailDelivery(builder.Configuration)
        .AddApiProblemDetails()
        .AddApiControllers()
        .AddApiVersioningAndDocs()
        .AddApiSecurity()
        .AddApiRateLimiting()
        .AddApiHealthChecks(builder.Configuration);

    var app = builder.Build();

    // Operator commands (no web server is started), e.g. creating the first Super Admin (B14).
    if (CreateSuperAdminCliCommand.IsRequested(args))
    {
        Environment.ExitCode = await CreateSuperAdminCliCommand.RunAsync(app.Services, args);
        return;
    }

    app.UseApiPipeline();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "SolvoSky EASM API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Entry point; public partial so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
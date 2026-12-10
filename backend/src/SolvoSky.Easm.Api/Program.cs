using Serilog;

using SolvoSky.Easm.Api.Commands;
using SolvoSky.Easm.Api.Common;
using SolvoSky.Easm.Api.Extensions;
using SolvoSky.Easm.Api.Security;
using SolvoSky.Easm.Application;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Infrastructure;
using SolvoSky.Easm.Infrastructure.Scanning;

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

    // Scanner defaults shown in Platform settings; the API itself never scans.
    builder.Services.Configure<ScanningOptions>(builder.Configuration.GetSection(ScanningOptions.SectionName));

    builder.Services
        .AddApiSettings(builder.Environment)
        .AddApplication()
        .AddAdminPanel()
        .AddWorkspace()
        .AddApiAuthentication() // before Infrastructure: replaces its anonymous ICurrentUser/ICurrentOrganization
        .AddInfrastructure(builder.Configuration, builder.Environment.EnvironmentName)
        .AddConnectionTests()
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

    // The module registry (sidebar, table columns) is reference data cached in Redis for an hour. Platform settings
    // refresh it on save; a migration or release restarts the API – so start every API with a fresh copy.
    await ReferenceDataCache.ClearOnStartupAsync(app.Services);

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

/// <summary>Clears cached reference data when the API starts (see Program).</summary>
internal static class ReferenceDataCache
{
    public static async Task ClearOnStartupAsync(IServiceProvider services)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAppCache>().RemoveByTagAsync(GetModuleRegistryHandler.CacheTag);
        }
#pragma warning disable CA1031 // A cache problem (e.g. Redis down) must never stop the API from starting.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Log.Warning(exception, "Could not clear the module registry cache at startup; it expires within an hour");
        }
    }
}
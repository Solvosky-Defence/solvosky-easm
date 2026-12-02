using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Caching;
using SolvoSky.Easm.Infrastructure.Catalog;
using SolvoSky.Easm.Infrastructure.Findings;
using SolvoSky.Easm.Infrastructure.Identity;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Discovery;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Whois;
using SolvoSky.Easm.Infrastructure.Security;
using SolvoSky.Easm.Infrastructure.Time;
using SolvoSky.Easm.Infrastructure.Workspace;

namespace SolvoSky.Easm.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services: database, cache, clock and readers.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        // Replaced by the API's token-based implementations in Phase B (register those before AddInfrastructure).
        services.TryAddScoped<ICurrentUser, AnonymousCurrentUser>();
        services.TryAddScoped<ICurrentOrganization, NoCurrentOrganization>();

        AddDatabase(services);
        AddCaching(services, configuration, environmentName);

        services.AddScoped<IModuleRegistryReader, ModuleRegistryReader>();

        AddIdentity(services, configuration);
        AddEmail(services);

        // Queueing scans is available everywhere (CPanel, onboarding); running them only in the Worker (AddScanEngine).
        services.AddOptions<ScanningOptions>();
        services.AddScoped<IScanQueue, ScanQueue>();
        services.AddScoped<IScanAdministration, ScanAdministration>();
        services.AddScoped<IFindingQueries, FindingQueries>();
        services.AddScoped<IFindingStore, FindingStore>();

        return services;
    }

    /// <summary>
    /// Scan engine for the Worker host (never the API): data-source HTTP clients behind the public-address guard,
    /// DNS verification, WHOIS/RDAP, the module scanners and the job runner. The host must register
    /// <see cref="JobOrganizationContext"/> as <c>ICurrentOrganization</c> and bind <see cref="ScanningOptions"/>.
    /// </summary>
    public static IServiceCollection AddScanEngine(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        foreach (var (name, timeout) in new[]
        {
            (DohClient.HttpClientName, TimeSpan.FromSeconds(15)),
            (CrtShSource.HttpClientName, TimeSpan.FromMinutes(3)),
            (CertSpotterSource.HttpClientName, TimeSpan.FromMinutes(1)),
            (TextSubdomainSource.HttpClientName, TimeSpan.FromSeconds(90)),
            (WhoisLookup.HttpClientName, TimeSpan.FromMinutes(1)),
        })
        {
            services.AddHttpClient(name, (serviceProvider, client) =>
                {
                    client.Timeout = timeout;
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(
                        serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ScanningOptions>>().Value.SafeUserAgent);
                })
                .ConfigurePrimaryHttpMessageHandler(OutboundSafety.CreatePublicHttpsHandler);
        }

        services.AddSingleton<IDnsOverHttps, DohClient>();
        services.AddSingleton<IWhoisLookup, WhoisLookup>();
        services.AddScoped<ISubdomainSource, CrtShSource>();
        services.AddScoped<ISubdomainSource, CertSpotterSource>();
        services.AddScoped<ISubdomainSource, HackerTargetSource>();
        services.AddScoped<ISubdomainSource, AlienVaultSource>();
        services.AddScoped<ISubdomainSource, AnubisSource>();
        services.AddScoped<ISubdomainSource, WaybackSource>();
        services.AddScoped<ISubdomainSource, UrlscanSource>();
        services.AddScoped<FindingWriter>();
        services.AddScoped<IModuleScanner, SubdomainMapperScanner>();
        services.AddScoped<IModuleScanner, WhoisWatchGuardScanner>();
        services.AddScoped<IScanJobProcessor, ScanJobRunner>();
        services.AddScoped<AutoScanScheduler>();
        return services;
    }

    private static void AddIdentity(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUserStore, UserStore>();
        services.AddScoped<IAuthStore, AuthStore>();
        services.AddScoped<AdminReferenceData>();
        services.AddScoped<IAdminStore, AdminStore>();
        services.AddScoped<IAdminQueries, AdminQueries>();
        services.AddScoped<IPermissionReader, PermissionReader>();
        services.AddScoped<IWorkspaceQueries, WorkspaceQueries>();

        // Key ring in the database so every API instance shares it (SEC-DATA-04).
        // Production: also encrypt keys at rest with a certificate or KMS (Phase K).
        services.AddDataProtection()
            .SetApplicationName("SolvoSky.Easm")
            .PersistKeysToDbContext<EasmDbContext>();
        services.AddSingleton<IStepTokenProtector, DataProtectionStepTokenProtector>();
        services.AddSingleton<IMfaSecretProtector, DataProtectionMfaSecretProtector>();

        services.AddHttpClient<ITurnstileVerifier, TurnstileVerifier>(client =>
        {
            client.BaseAddress = new Uri("https://challenges.cloudflare.com/");
            client.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddScoped<IPlatformSettings, PlatformSettingsReader>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<ICommonPasswordList, EmbeddedCommonPasswordList>();

        // Secure default: the breach check is on unless explicitly switched off (automated tests only).
        var checkBreached = !bool.TryParse(configuration[$"{PasswordPolicySettings.SectionName}:CheckBreachedPasswords"], out var configured) || configured;
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new PasswordPolicySettings { CheckBreachedPasswords = checkBreached }));

        // Fixed, trusted host over HTTPS only; short timeout so sign-up/password change never hangs (SEC-IO-07).
        services.AddHttpClient<IBreachedPasswordChecker, PwnedPasswordsChecker>(client =>
        {
            client.BaseAddress = new Uri("https://api.pwnedpasswords.com/");
            client.Timeout = TimeSpan.FromSeconds(3);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SolvoSkyEASM/1.0");
        });
    }

    /// <summary>
    /// E-mail outbox and SMTP sender. Settings (section Email) are bound and validated by the host; without them
    /// e-mail is off and invitations keep the manual flow. The background processor is added by the API only.
    /// </summary>
    private static void AddEmail(IServiceCollection services)
    {
        services.AddOptions<EmailOptions>();
        services.AddScoped<IEmailOutbox, EfEmailOutbox>();
        services.TryAddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<EmailOutboxWorker>();
    }

    private static void AddDatabase(IServiceCollection services)
    {
        services.AddScoped<AuditingInterceptor>();

        services.AddDbContext<EasmDbContext>((serviceProvider, options) =>
        {
            // Runtime connection uses the least-privilege role easm_app (DML only). Migrations run separately
            // as easm_owner – never from the running application (docs/foundation/12).
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Postgres") ?? string.Empty;

            options
                .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
                .AddInterceptors(serviceProvider.GetRequiredService<AuditingInterceptor>());

            // Never enable sensitive data logging: it would write parameter values (personal data) to logs.
        });
    }

    private static void AddCaching(IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 1024 * 1024; // 1 MB – large results are not cached.
            options.MaximumKeyLength = 512;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),
                LocalCacheExpiration = TimeSpan.FromMinutes(1),
            };
        });

        // L2 (shared) cache. Without Redis the app runs with the in-process L1 cache only (Development);
        // Staging/Production require Redis (validated by the API at startup).
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
        {
            services.AddStackExchangeRedisCache(options => options.Configuration = redis);
        }

        services.AddSingleton(new CacheKeyPrefix(CacheKeyPrefix.FromEnvironment(environmentName)));
        services.AddSingleton<IAppCache, HybridAppCache>();
    }
}
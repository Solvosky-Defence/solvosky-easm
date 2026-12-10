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
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Caching;
using SolvoSky.Easm.Infrastructure.Catalog;
using SolvoSky.Easm.Infrastructure.Dashboard;
using SolvoSky.Easm.Infrastructure.Findings;
using SolvoSky.Easm.Infrastructure.Identity;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope;
using SolvoSky.Easm.Infrastructure.Modules.InfraSight;
using SolvoSky.Easm.Infrastructure.Modules.MailShield;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch;
using SolvoSky.Easm.Infrastructure.Notifications;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;
using SolvoSky.Easm.Infrastructure.Security;
using SolvoSky.Easm.Infrastructure.Settings;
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
        services.AddScoped<ISettingsStore, SettingsStore>();
        services.AddScoped<ISuperAdminStore, SuperAdminStore>();
        services.AddSingleton<IScanningServerDefaults, ScanningServerDefaults>();
        services.AddScoped<IFindingQueries, FindingQueries>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped<IFindingStore, FindingStore>();

        return services;
    }

    /// <summary>
    /// Connection tests for CPanel → Platform settings → Providers &amp; e-mail. API only; the Worker has its own clients
    /// (<see cref="AddScanEngine"/>).
    /// </summary>
    public static IServiceCollection AddConnectionTests(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScannerHttpClient(Integrations.HttpClientName, TimeSpan.FromSeconds(15));
        services.AddScannerHttpClient(DohClient.HttpClientName, TimeSpan.FromSeconds(15));
        services.AddScoped<IIntegrations, Integrations>();
        return services;
    }

    /// <summary>
    /// Scan engine for the Worker host (never the API): the shared core (DNS verification behind the public-address
    /// guard, finding writer, job runner, auto-scan scheduler) plus every module's scanners. The host must register
    /// <see cref="JobOrganizationContext"/> as <c>ICurrentOrganization</c> and bind <see cref="ScanningOptions"/>.
    /// A new module adds one line here (its own Add…Module in Modules/&lt;Module&gt;/).
    /// </summary>
    public static IServiceCollection AddScanEngine(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Scanner settings: configuration plus the values saved in the CPanel, re-read while the Worker runs.
        services.AddSingleton<LiveScanningOptions>();
        services.AddSingleton<Microsoft.Extensions.Options.IOptions<ScanningOptions>>(sp => sp.GetRequiredService<LiveScanningOptions>());
        services.AddScoped<ScanningSettingsRefresher>();

        // Shared core.
        services.AddScannerHttpClient(DohClient.HttpClientName, TimeSpan.FromSeconds(15));
        services.AddSingleton<IDnsOverHttps, DohClient>();
        services.AddScoped<FindingWriter>();
        services.AddScoped<AssetObservationWriter>();
        services.AddScoped<HistoryRetention>();
        services.AddScannerHttpClient(IpApiGeolocator.HttpClientName, TimeSpan.FromSeconds(20));
        // IP location services, tried in this order; a rate-limited one is skipped for the rest of the run.
        services.AddScoped<IGeoProvider, IpInfoGeolocator>();
        services.AddScoped<IGeoProvider, FreeIpApiGeolocator>();
        services.AddScoped<IGeoProvider, IpApiGeolocator>();
        services.AddScoped<IIpGeolocator, ChainedGeolocator>();
        services.AddScoped<IpGeolocationRefresher>();
        services.AddScoped<IScanJobProcessor, ScanJobRunner>();
        services.AddScoped<AutoScanScheduler>();

        // Modules.
        services.AddAssetScopeModule();
        services.AddMailShieldModule();
        services.AddInfraSightModule();
        services.AddSurfaceWatchModule();
        services.AddRepuTracModule();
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

        // Key ring in the database so every API instance and the Worker share it (SEC-DATA-04), encrypted at rest with
        // the certificate from the secret store when one is configured (DataProtection:KeyCertificate).
        var dataProtection = services.AddDataProtection()
            .SetApplicationName("SolvoSky.Easm")
            .PersistKeysToDbContext<EasmDbContext>();
        var keyCertificate = DataProtectionKeyEncryption.LoadCertificate(
            configuration[DataProtectionKeyEncryption.CertificateSetting],
            configuration[DataProtectionKeyEncryption.PasswordSetting]);
        if (keyCertificate is not null)
        {
            dataProtection.ProtectKeysWithCertificate(keyCertificate);
        }

        services.AddSingleton(new DataProtectionKeyEncryptionState(keyCertificate is not null));
        services.AddHostedService<DataProtectionKeyEncryptionCheck>();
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

        // Brevo's HTTPS API (Email:Transport = BrevoApi) for hosts that block SMTP ports; SMTP otherwise.
        services.AddScoped<SmtpEmailSender>();
        services.AddHttpClient<BrevoApiEmailSender>(client =>
        {
            client.BaseAddress = BrevoApiEmailSender.BaseAddress;
            client.Timeout = TimeSpan.FromSeconds(120); // per-request limit: Email:BrevoApi:TimeoutSeconds
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SolvoSkyEASM/1.0");
        });
        services.TryAddScoped<IEmailSender>(sp =>
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value.Transport == EmailTransport.BrevoApi
                ? sp.GetRequiredService<BrevoApiEmailSender>()
                : sp.GetRequiredService<SmtpEmailSender>());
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
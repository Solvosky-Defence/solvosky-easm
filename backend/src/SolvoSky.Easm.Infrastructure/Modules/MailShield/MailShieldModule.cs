using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Infrastructure.Modules.MailShield.Bimi;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.EmailSpoofing;
using SolvoSky.Easm.Infrastructure.Modules.MailShield.MailSecurity;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.MailShield;

/// <summary>
/// Email Security module (code "mailshield", Worker only): Email Spoofing, Mail Security and BIMI Records scanners.
/// </summary>
internal static class MailShieldModule
{
    public static IServiceCollection AddMailShieldModule(this IServiceCollection services)
    {
        // MTA-STS policy files, BIMI logos and certificates: validated HTTPS, public addresses, no redirects.
        services.AddScannerHttpClient(MailWeb.HttpClientName, TimeSpan.FromSeconds(20));
        services.AddScoped<IModuleScanner, EmailSpoofingScanner>();
        services.AddScoped<IModuleScanner, MailSecurityScanner>();
        services.AddScoped<IModuleScanner, BimiScanner>();
        return services;
    }
}

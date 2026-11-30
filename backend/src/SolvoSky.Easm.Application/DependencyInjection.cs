using FluentValidation;

using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Identity;

namespace SolvoSky.Easm.Application;

public static class DependencyInjection
{
    /// <summary>Registers Application-layer services: validators and use-case handlers.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: false);

        // Use-case handlers (one class per use case – docs/foundation/01).
        services.AddScoped<GetModuleRegistryHandler>();
        services.AddScoped<PasswordPolicy>();
        services.AddScoped<CreateSuperAdminHandler>();

        return services;
    }

    /// <summary>
    /// Sign-in use cases. Registered only by the API, which also provides the token issuer (the Worker never signs
    /// anybody in).
    /// </summary>
    public static IServiceCollection AddSignIn(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<SignInService>();
        services.AddScoped<PasswordSignInHandler>();
        services.AddScoped<MfaSignInHandler>();
        services.AddScoped<SetInitialPasswordHandler>();
        services.AddScoped<BeginMfaEnrolmentHandler>();
        services.AddScoped<ConfirmMfaEnrolmentHandler>();
        services.AddScoped<RefreshSessionHandler>();
        services.AddScoped<SignOutHandler>();
        services.AddScoped<SessionValidator>();

        return services;
    }
}
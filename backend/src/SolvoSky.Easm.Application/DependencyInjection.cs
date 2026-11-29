using FluentValidation;

using Microsoft.Extensions.DependencyInjection;

using SolvoSky.Easm.Application.Catalog;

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

        return services;
    }
}
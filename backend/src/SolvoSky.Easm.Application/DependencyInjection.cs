using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace SolvoSky.Easm.Application;

public static class DependencyInjection
{
    /// <summary>Registers Application-layer services: validators (and later use-case handlers).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: false);

        return services;
    }
}

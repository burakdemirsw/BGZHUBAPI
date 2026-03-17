using ExternalServices.Ticimax;
using ExternalServices.Ticimax.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace ExternalServices;

/// <summary>
/// ExternalServices DI kayıtları.
/// </summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddExternalServices(this IServiceCollection services)
    {
        // Ticimax servisi
        services.AddScoped<ITicimaxService, TicimaxService>();

        return services;
    }
}

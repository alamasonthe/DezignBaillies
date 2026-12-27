using DezignBaillies.Contracts.Contributions;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

public static class BootstrapOrchestrator
{
    public static IServiceCollection Initialize(this IServiceCollection services, InterfaceTypeEnum interfaceType)
    {
        services.InitializeInfrastructure();
        services.InitializeApplication();
        services.RegisterModules(interfaceType);
        return services;
    }
}

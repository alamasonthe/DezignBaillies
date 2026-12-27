using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

public static class BootstrapOrchestrator
{
    public static IServiceCollection Initialize(this IServiceCollection services)
    {
        services.InitializeInfrastructure();
        services.InitializeApplication();
        services.RegisterModules();
        return services;
    }
}

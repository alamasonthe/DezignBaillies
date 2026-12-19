using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

public static class BootstrapOrchestrator
{
    public static async Task<IServiceCollection> Initialize(this IServiceCollection services)
    {
        var moduleProvider = services.InitializeInfrastructure();
        services.InitializeApplication();
        await services.InitializeModulesAsync(moduleProvider);

        return services;
    }
}

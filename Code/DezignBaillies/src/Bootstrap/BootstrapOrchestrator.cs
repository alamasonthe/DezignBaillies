using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

public static class BootstrapOrchestrator
{
    public static IServiceCollection Initialize(this IServiceCollection services,
        Func<IServiceProvider, Type, object>? activateContribution = null)
    {
        services.InitializeInfrastructure();
        services.InitializeApplication();
        services.RegisterModules(activateContribution ??
            ((provider, type) => ActivatorUtilities.CreateInstance(provider, type)));
        return services;
    }
}

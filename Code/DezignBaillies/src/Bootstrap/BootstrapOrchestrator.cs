using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Persistence;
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

    /// <summary>Starts the application once its services are registered. The interface waits for the modules before it shows its window.</summary>
    /// <returns>The loading of the modules, and the preparation of the data. The second one gives the reason why the data cannot be used, or null.</returns>
    public static (Task Modules, Task<string?> Storage) Start(this IServiceProvider provider)
    {
        // The first use of Entity Framework is slow, so neither the modules nor the window wait for it.
        var storage = Task.Run(provider.GetRequiredService<IApplicationStorage>().PrepareAsync);
        return (provider.InitializeModulesAsync(), storage);
    }
}

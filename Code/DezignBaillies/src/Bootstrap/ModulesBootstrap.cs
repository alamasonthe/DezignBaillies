using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Modules;
using DezignBaillies.Application.Modules.Definitions;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Modules;
using Microsoft.Extensions.DependencyInjection;
using ModuleProvider;

namespace Bootstrap;

public static class ModulesBootstrap
{
    internal static void RegisterModules(this IServiceCollection services,
        Func<IServiceProvider, Type, object> activateContribution)
    {
        services.AddSingleton<IModuleProvider>(provider => new FileModuleProvider(
            Path.Combine(AppContext.BaseDirectory, "Modules"),
            (type, info, implementation) => new Contribution
            {
                Type = type,
                Info = info,
                ImplementationType = implementation,
                Factory = target => activateContribution(provider, target)
            }));

        services.AddSingleton<IModuleDefinition, DbProviderDefinition>();
        services.AddSingleton<IModuleDefinition, SchemaProviderDefinition>();
        services.AddSingleton<IModuleDefinitionProvider, ModuleDefinitionProvider>();
        services.AddSingleton<ContributionContractProvider>();
        services.AddSingleton<IModuleValidator, ModuleValidator>();
        services.AddSingleton<IModuleCatalog, ModuleCatalog>();
        services.AddSingleton<ICatalogService, CatalogService>();
    }

    public static Task<IModuleCatalog> InitializeModulesAsync(this IServiceProvider provider)
    {
        return provider.GetRequiredService<ICatalogService>().BuildAsync();
    }
}

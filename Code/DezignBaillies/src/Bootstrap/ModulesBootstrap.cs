using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap;

internal static class ModulesBootstrap
{
    internal static async Task InitializeModulesAsync(this IServiceCollection services, IModuleProvider modules)
    {
        var catalogService = new CatalogService(modules);
        var catalog = await catalogService.BuildAsync();
        services.AddSingleton<ICatalogService>(catalogService);
        services.AddSingleton<IModuleCatalog>(catalog);

        foreach (var error in catalog.Errors)
            System.Diagnostics.Trace.TraceError("{0}", error);

        foreach (var entry in catalog.Entries)
        {
            services.AddTransient(entry.Contract, provider =>
            {
                var instance = (IContribution)ActivatorUtilities.CreateInstance(provider, entry.Implementation);
                instance.Info = entry.Contribution;
                return instance;
            });
        }
    }
}

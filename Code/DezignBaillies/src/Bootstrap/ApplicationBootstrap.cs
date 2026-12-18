using Microsoft.Extensions.DependencyInjection;
using DezignBaillies.Contracts.DbSchema;
using DezignBaillies.Contracts.Interfaces;
using CrossCutting = DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Application.DbSchema;
using DezignBaillies.Application.Services;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace Bootstrap
{
    public static class ApplicationBootstrap
    {
        public static async Task<IServiceCollection> Initialize(this IServiceCollection services)
        {
            services.AddSingleton<IEntityFactory, EntityFactory>();

            services.AddSingleton<CrossCutting.ISettingsService, SettingsJson.SettingsService>();
            services.AddSingleton<ISettingsService, SettingsService>();

            var modules = new ModuleService();
            var catalogService = new CatalogService(modules);
            var catalog = await catalogService.BuildAsync(Path.Combine(AppContext.BaseDirectory, "Modules"));
            services.AddSingleton<IModuleService>(modules);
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

            return services;
        }
    }
}

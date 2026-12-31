using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures;
using DezignBaillies.Contracts.Modules;
using Microsoft.Extensions.DependencyInjection;
using ModuleProvider;

namespace Bootstrap;

public static class ModulesBootstrap
{
    internal static void RegisterModules(this IServiceCollection services, InterfaceTypeEnum interfaceType)
    {
        services.AddSingleton<IInterfaceContext>(new InterfaceContext { InterfaceType = interfaceType });

        var modulesPath = Path.Combine(AppContext.BaseDirectory, "Modules");
        services.AddSingleton<IModuleProvider>(provider => new FileModuleProvider(
            modulesPath, provider.GetRequiredService<IInterfaceContext>(),
            type => ActivatorUtilities.CreateInstance(provider, type)));

        services.AddSingleton<IFeatureCatalog, FeatureCatalog>();
        services.AddSingleton<IModuleLoadReport, ModuleLoadReport>();
        services.AddSingleton<CatalogService>();

        services.AddSingleton<IDatabaseAnalysisService, DatabaseAnalysisService>();
        services.AddSingleton<IDiagramGenerationService, DiagramGenerationService>();
        services.AddSingleton<IDiagramVisualizationService, DiagramVisualizationService>();
        services.AddSingleton<ISqlSyntaxService, SqlSyntaxService>();
        services.AddSingleton<ISqlExecutionService, SqlExecutionService>();
    }

    public static Task InitializeModulesAsync(this IServiceProvider provider)
    {
        return provider.GetRequiredService<CatalogService>().BuildAsync();
    }
}

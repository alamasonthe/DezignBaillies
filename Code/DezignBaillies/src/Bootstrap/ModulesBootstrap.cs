using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Application.ModuleFeatures.SqlSyntax;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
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
    }

    public static Task InitializeModulesAsync(this IServiceProvider provider)
    {
        return provider.GetRequiredService<CatalogService>().BuildAsync();
    }
}

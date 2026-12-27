using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Application.ModuleFeatures.Shared;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Contributions;
using DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.Catalog;
using Microsoft.Extensions.DependencyInjection;
using ModuleProvider;
using DezignBaillies.Contracts.Modules;

namespace Bootstrap;

public static class ModulesBootstrap
{
    internal static void RegisterModules(this IServiceCollection services,
        Func<IServiceProvider, Type, object> activateContribution)
    {
        services.AddSingleton<IModuleProvider>(new FileModuleProvider(
            Path.Combine(AppContext.BaseDirectory, "Modules")));

        /*
        services.AddSingleton<IModuleProvider>(provider => new FileModuleProvider(
            Path.Combine(AppContext.BaseDirectory, "Modules"),
            (type, info, implementation) => new Contribution
            {
                Type = type,
                Info = info,
                ImplementationType = implementation,
                Factory = target => activateContribution(provider, target)
            }));
        */

        // services.AddSingleton<IModuleDefinition, DbProviderDefinition>();
        // services.AddSingleton<IModuleDefinition, SchemaProviderDefinition>();
        // services.AddSingleton<ModuleDefinitionProvider>();
        // services.AddSingleton<ContributionContractProvider>();
        services.AddSingleton<ModuleValidator>();
        services.AddSingleton<IFeatureCatalog, FeatureCatalog>();
        // services.AddSingleton<ICatalogService, CatalogService>();
        services.AddSingleton<CatalogService>();
        services.AddSingleton<IDatabaseAnalysisService, DatabaseAnalysisService>();
        services.AddSingleton<IDiagramGenerationService, DiagramGenerationService>();
        services.AddSingleton<IDiagramVisualizationService, DiagramVisualizationService>();
        services.AddSingleton<IModuleSettingsService, ModuleSettingsService>();
    }

    public static Task<IFeatureCatalog> InitializeModulesAsync(this IServiceProvider provider)
    {
        return provider.GetRequiredService<CatalogService>().BuildAsync();
    }
}

using DezignBaillies.Application.Contributions;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService
{
    private ILogger _logger;
    private IModuleProvider _moduleProvider;
    private IFeatureCatalog _catalog;

    public CatalogService(IModuleProvider moduleProvider,
    IFeatureCatalog catalog, ILogger logger) // : ICatalogService
    {
        _logger = logger;
        _moduleProvider = moduleProvider;
        _catalog = catalog;
    }

    /*
    public IList<IContribution> GetContributions<TContract>() where TContract : class
    {
        return catalog.Modules
            .SelectMany(module => module.Contributions)
            .Where(item => contracts.GetContract(item.Type) == typeof(TContract))
            .ToList();
    }
    */

    public IContribution? GetContribution<TContract>(IModule module) where TContract : class
    {
        return FindContributions<TContract>(module).SingleOrDefault();
    }

    public TPage? ResolvePage<TPage>(IModule module, InterfaceTypeEnum interfaceType)
        where TPage : class, IModulePage
    {
        return FindContributions<TPage>(module)
            .Select(item => item.CreateInstance<TPage>())
            .SingleOrDefault(page => page.InterfaceType == interfaceType);
    }

    private IEnumerable<IContribution> FindContributions<TContract>(IModule module) where TContract : class
    {
        ArgumentNullException.ThrowIfNull(module);
        /*
        return catalog.Modules.Contains(module)
            ? module.Contributions.Where(item => contracts.GetContract(item.Type) == typeof(TContract))
            : [];
        */
        return [];
    }

    public async Task<IFeatureCatalog> BuildAsync()
    {
        var catalog = new FeatureCatalog();

        try
        {
            var modules = await _moduleProvider.GetModuleInfosAsync();

#if DEBUG
            foreach (var module in modules)
            {
                _logger.Log(Microsoft.Extensions.Logging.LogLevel.Debug,
                    $"[{nameof(CatalogService)}.{nameof(BuildAsync)}]: {module.Name} - {module.FilePath}");
            }
#endif
            foreach (var module in modules)
            {
                /*
                var contributions = await _moduleProvider.GetContributionsAsync(module);

                foreach (var contribution in contributions)
                {
                    var entry = CreateCatalogEntry(module, contribution);

                    switch (contribution.Instance)
                    {
                        case IDatabaseAnalysis analysis:
                            var analysisEntry = CreateCatalogEntry(module, contribution, analysis);
                            catalog.DatabaseAnalyses.Add(contribution.Id, analysisEntry);
                            break;

                        case IDiagramGeneration generator:
                            var generatorEntry = CreateCatalogEntry(module, contribution, generator);
                            catalog.DiagramGenerators.Add(contribution.Id, generatorEntry);
                            break;

                        case IDiagramVisualization viewer:
                            var viewerEntry = CreateCatalogEntry(module, contribution, viewer);

                            foreach (var format in contribution.SupportedFormats)
                            {
                                if (!catalog.DiagramViewers.TryGetValue(format, out var viewers))
                                {
                                    viewers = [];
                                    catalog.DiagramViewers.Add(format, viewers);
                                }

                                viewers.Add(viewerEntry);
                            }
                            break;
                    }
                }
                */
            }
        }
        catch (Exception ex)
        {
            _logger.Log(Microsoft.Extensions.Logging.LogLevel.Error, ex.Message);
        }

        /*
        foreach (var moduleManifest in await moduleProvider.GetModuleManifestsAsync())
        {
            foreach (var contributionManifest in moduleManifest.Contributions
                         .Where(c => c.Active))
            {
                // 2. Load assembly
                // var assembly = LoadAssembly(moduleManifest, contributionManifest);

                // 3. Resolve implementation type
                // var type = ResolveType(assembly, contributionManifest);

                // 4. Validate contract
                // if (!ValidateContract(type, contributionManifest))
                //     continue;

                // 5. Instantiate contribution
                // var instance = CreateInstance(type);

                // 6. Register contribution in catalog
                // if (instance != null)
                //     RegisterContribution(catalog, moduleManifest, contributionManifest, instance);
            }
        }
        */

        return catalog;
    }

    /*
    private void RegisterContribution(
        IFeatureCatalog catalog,
        IModuleManifest moduleManifest,
        IContributionManifest contribution,
    object instance)
    {
        switch (contribution.Type)
        {
            case ContributionTypeEnum.DatabaseAnalysis:
                catalog.DatabaseAnalyses.Add(
                    contribution.Id,
                    CreateEntry<IDatabaseAnalysis>(
                        moduleManifest, contribution, instance));
                break;

            case ContributionTypeEnum.DiagramGeneration:
                catalog.DiagramGenerators.Add(
                    contribution.Id,
                    CreateEntry<IDiagramGeneration>(
                        moduleManifest, contribution, instance));
                break;

            case ContributionTypeEnum.DiagramVisualization:
                var viewer = CreateEntry<IDiagramVisualization>(
                    moduleManifest, contribution, instance);

                foreach (var format in contribution.SupportedFormats)
                {
                    if (!catalog.DiagramViewers.TryGetValue(format, out var viewers))
                    {
                        viewers = [];
                        catalog.DiagramViewers.Add(format, viewers);
                    }

                    viewers.Add(viewer);
                }
                break;
        }
    }
    */
}


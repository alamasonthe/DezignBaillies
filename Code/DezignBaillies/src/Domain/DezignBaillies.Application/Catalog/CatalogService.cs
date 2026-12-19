using DezignBaillies.Application.Modules;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService(
    IModuleCatalog catalog,
    IModuleProvider modules,
    IModuleDefinitionProvider definitions,
    ContributionContractProvider contracts,
    IModuleValidator validator) : ICatalogService
{
    public IList<IContribution> GetContributions<TContract>() where TContract : class
    {
        return catalog.Modules
            .SelectMany(module => module.Contributions)
            .Where(item => contracts.GetContract(item.Type) == typeof(TContract))
            .ToList();
    }

    public async Task<IModuleCatalog> BuildAsync()
    {
        var validatedModules = new List<IModule>();

        foreach (var source in await modules.GetModulesAsync())
        {
            try
            {
                if (definitions.GetDefinition(source.Type) is null)
                {
                    // TODO: module loading failed -> log
                    continue;
                }

                var module = new Module
                {
                    Type = source.Type,
                    Info = source.Info,
                    Contributions = source.LoadContributions()
                };

                if (!validator.IsValid(module))
                {
                    // TODO: module loading failed -> log
                    continue;
                }

                validatedModules.Add(module);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // TODO: module loading failed -> log
                continue;
            }
        }

        catalog.Modules = validatedModules;
        return catalog;
    }
}

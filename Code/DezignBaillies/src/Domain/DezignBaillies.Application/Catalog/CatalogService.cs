using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions.Type;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogService(IModuleProvider modules) : ICatalogService
{
    public async Task<IModuleCatalog> BuildAsync()
    {
        var catalog = new ModuleCatalog();
        foreach (var module in await modules.GetModulesAsync(catalog.Errors))
        {
            try
            {
                var previousCount = catalog.Entries.Count;
                LoadContributions(module, catalog);
                if (catalog.Entries.Count > previousCount)
                    catalog.Modules.Add(module);
            }
            catch (Exception error)
            {
                catalog.Errors.Add($"{module.Name}: {error.Message}");
            }
        }
        return catalog;
    }

    private static void LoadContributions(IModuleSource module, ModuleCatalog catalog)
    {
        Type[] contracts = module.Type switch
        {
            ModuleTypeEnum.DbProvider => [typeof(IDatabaseSchemaExtractor), typeof(IConnectionPage)],
            ModuleTypeEnum.SchemaProvider => [typeof(IDiagramBuilder), typeof(IViewerPage)],
            _ => throw new InvalidOperationException("Unknown module type.")
        };

        foreach (var item in module.Contributions.Where(item => item.Active))
        {
            try
            {
                var contract = contracts.SingleOrDefault(type => type.Name == item.InterfaceType)
                    ?? throw new InvalidOperationException($"Unsupported contract '{item.InterfaceType}'.");
                var type = module.LoadContribution(item);
                if (!type.IsVisible || type.IsAbstract || type.ContainsGenericParameters ||
                    !contract.IsAssignableFrom(type) || type.GetConstructors().Length == 0)
                    throw new InvalidOperationException($"Expected a public implementation of {contract.Name}.");

                catalog.Entries.Add(new CatalogEntry
                {
                    Module = module, Contribution = item, Contract = contract, Implementation = type
                });
            }
            catch (Exception error)
            {
                catalog.Errors.Add($"{module.Name} ({item.ClassName}): {error.Message}");
            }
        }
    }
}

using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog;

public interface ICatalogService
{
    /// <summary>Publishes the validated catalog once discovery completes.</summary>
    Task<IFeatureCatalog> BuildAsync();

    /// <summary>Returns descriptors matching the declared contract in the last completed catalog, or an empty list before the first build.</summary>
    IList<IContribution> GetContributions<TContract>() where TContract : class;

    /// <summary>Returns the single matching descriptor in the selected module, or null if absent.</summary>
    IContribution? GetContribution<TContract>(IModule module) where TContract : class;

    /// <summary>Creates a matching page on the calling thread. Returns null if absent and throws if ambiguous.</summary>
    TPage? ResolvePage<TPage>(IModule module, InterfaceTypeEnum interfaceType) where TPage : class, IModulePage;
}

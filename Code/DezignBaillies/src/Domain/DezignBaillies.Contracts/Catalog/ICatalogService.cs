using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Catalog;

public interface ICatalogService
{
    /// <summary>Publishes the validated catalog once discovery completes.</summary>
    Task<IModuleCatalog> BuildAsync();

    /// <summary>Returns descriptors matching the declared contract in the last completed catalog, or an empty list before the first build.</summary>
    IList<IContribution> GetContributions<TContract>() where TContract : class;
}

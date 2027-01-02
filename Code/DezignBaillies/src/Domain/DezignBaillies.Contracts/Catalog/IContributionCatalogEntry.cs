using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog
{
    public interface IContributionCatalogEntry<T>
    {
        IModule Module { get; set; }
        IContribution Contribution { get; set; }
        T Instance { get; set; }
    }
}

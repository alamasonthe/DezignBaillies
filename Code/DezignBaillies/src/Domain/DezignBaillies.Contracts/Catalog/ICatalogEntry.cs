using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog
{
    public interface ICatalogEntry<T>
    {
        IModuleInfo ModuleInfo { get; set; }
        IContributionInfo ContributionInfo { get; set; }
        T Instance { get; set; }
    }
}

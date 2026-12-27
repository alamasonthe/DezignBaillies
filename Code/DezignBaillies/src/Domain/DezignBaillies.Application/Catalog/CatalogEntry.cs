using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class CatalogEntry<T> : ICatalogEntry<T>
{
    public required IModuleInfo ModuleInfo { get; set; }
    public required IContributionInfo ContributionInfo { get; set; }
    public required T Instance { get; set; }
}

using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog;

public interface ICatalogEntry
{
    IModuleInfo Module { get; set; }
    IContributionInfo Contribution { get; set; }
    Type Contract { get; set; }
    Type Implementation { get; set; }
}

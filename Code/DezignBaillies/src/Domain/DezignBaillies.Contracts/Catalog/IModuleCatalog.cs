using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog;

public interface IModuleCatalog
{
    IList<IModuleInfo> Modules { get; set; }
    IList<ICatalogEntry> Entries { get; set; }
    IList<string> Errors { get; set; }
    IList<ICatalogEntry> Filter<T>() where T : IContribution;
}

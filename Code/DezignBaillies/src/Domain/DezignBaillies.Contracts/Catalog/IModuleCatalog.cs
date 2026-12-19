using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Contracts.Catalog;

public interface IModuleCatalog
{
    IList<IModule> Modules { get; set; }
}

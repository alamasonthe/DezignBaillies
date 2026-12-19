using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Catalog;

public class ModuleCatalog : IModuleCatalog
{
    public IList<IModule> Modules { get; set; } = [];
}

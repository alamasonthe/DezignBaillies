using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class Module : IModule
{
    // public ModuleTypeEnum Type { get; set; }
    public required IModuleInfo Info { get; set; }
    public IList<IContribution> Contributions { get; set; } = [];
}

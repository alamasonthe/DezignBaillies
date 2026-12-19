using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModule
{
    ModuleTypeEnum Type { get; set; }
    IModuleInfo Info { get; set; }
    IList<IContribution> Contributions { get; set; }
}

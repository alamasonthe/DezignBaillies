using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModule
{
    IModuleInfo Info { get; set; }
    IList<IContribution> Contributions { get; set; }
}

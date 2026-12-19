using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleSource
{
    ModuleTypeEnum Type { get; set; }
    IModuleInfo Info { get; set; }

    /// <summary>Loads all active contributions or throws if any cannot be loaded.</summary>
    IList<IContribution> LoadContributions();
}

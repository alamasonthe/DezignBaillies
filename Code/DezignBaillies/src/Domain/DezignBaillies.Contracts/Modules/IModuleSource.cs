using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleSourceMERDEDECHATGPT
{
    IModuleInfo Info { get; set; }

    /// <summary>Loads all active contributions or throws if any cannot be loaded.</summary>
    IList<IContribution> LoadContributions();
}

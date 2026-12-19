using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleDefinition
{
    ModuleTypeEnum Type { get; set; }
    IList<IContributionRequirement> Requirements { get; set; }
}

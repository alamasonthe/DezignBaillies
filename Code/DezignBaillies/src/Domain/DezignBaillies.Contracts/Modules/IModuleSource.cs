using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleSource : IModuleInfo
{
    System.Type LoadContribution(IContributionInfo contribution);
}

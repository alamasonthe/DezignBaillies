using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleLoadResult
{
    IModuleInfo ModuleInfo { get; set; }
    IList<IContributionLoadResult> Contributions { get; set; }
    LoadStatusEnum Status { get; set; }
    string? ErrorMessage { get; set; }
}

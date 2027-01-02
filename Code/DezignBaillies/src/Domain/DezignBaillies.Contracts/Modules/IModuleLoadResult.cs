
namespace DezignBaillies.Contracts.Modules;

public interface IModuleLoadResult
{
    IModule Module { get; set; }
    IList<IContributionLoadResult> Contributions { get; set; }
    ModuleLoadStatusEnum Status { get; set; }
    string? ErrorMessage { get; set; }
}

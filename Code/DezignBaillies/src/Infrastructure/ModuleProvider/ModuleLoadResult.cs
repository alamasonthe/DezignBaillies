using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class ModuleLoadResult : IModuleLoadResult
{
    public required IModule Module { get; set; }
    public IList<IContributionLoadResult> Contributions { get; set; } = [];
    public ModuleLoadStatusEnum Status { get; set; }
    public string? ErrorMessage { get; set; }
}

using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class ModuleLoadResult : IModuleLoadResult
{
    public required IModuleInfo ModuleInfo { get; set; }
    public IList<IContributionLoadResult> Contributions { get; set; } = [];
    public LoadStatusEnum Status { get; set; }
    public string? ErrorMessage { get; set; }
}

using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class ModuleLoadReport : IModuleLoadReport
{
    public IList<IModuleLoadResult> Modules { get; set; } = [];
}

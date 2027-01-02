using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class Module : IModule
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public IList<IContribution> Contributions { get; set; } = [];
    public ModuleLoadStatusEnum Status { get; set; }
    public string? ErrorMessage { get; set; }
}

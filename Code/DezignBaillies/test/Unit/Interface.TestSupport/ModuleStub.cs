using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace TestSupport;

public class ModuleStub : IModule
{
    public string Name { get; set; } = "Example module";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string FilePath { get; set; } = "module.json";
    public IList<IContribution> Contributions { get; set; } = [];
    public ModuleLoadStatusEnum Status { get; set; }
    public string? ErrorMessage { get; set; }
}

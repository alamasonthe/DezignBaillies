using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModule
{
    string Name { get; set; }
    string Version { get; set; }
    string Author { get; set; }
    string Description { get; set; }
    string FilePath { get; set; }
    IList<IContribution> Contributions { get; set; }
    ModuleLoadStatusEnum Status { get; set; }

    /// <summary>Why the module is not loaded, or null.</summary>
    string? ErrorMessage { get; set; }
}

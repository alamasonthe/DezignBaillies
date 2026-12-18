using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Contracts.Modules;

public interface IModuleInfo
{
    ModuleTypeEnum Type { get; set; }
    string Name { get; set; }
    string Version { get; set; }
    string Author { get; set; }
    string Description { get; set; }
    string FilePath { get; set; }
    string Assembly { get; set; }
    IList<IContributionInfo> Contributions { get; set; }
}

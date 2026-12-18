using System.Text.Json.Serialization;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace DezignBaillies.Application.Modules;

public class ModuleInfo : IModuleInfo
{
    [JsonRequired]
    public ModuleTypeEnum Type { get; set; }
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string FilePath { get; set; } = "module.json";
    public string Assembly { get; set; } = "";
    public IList<IContributionInfo> Contributions { get; set; } = [];
}

public class ContributionInfo : IContributionInfo
{
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public string InterfaceType { get; set; } = "";
    public string? Assembly { get; set; }
    public string ClassName { get; set; } = "";
    public bool Active { get; set; }
}

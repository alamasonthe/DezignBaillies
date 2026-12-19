using System.Text.Json.Serialization;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace ModuleProvider;

internal class ModuleManifest : IModuleInfo
{
    public required ModuleTypeEnum Type { get; set; }
    public required string Name { get; set; }
    public string Version { get; set; } = "";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    [JsonIgnore]
    public string FilePath { get; set; } = "";
    public required string Assembly { get; set; }
    public required IList<ContributionManifest> Contributions { get; set; }
}

internal class ContributionManifest : IContributionInfo
{
    public required ContributionTypeEnum Type { get; set; }
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Assembly { get; set; }
    public required string ClassName { get; set; }
    public bool Active { get; set; }
}

using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace TestSupport;

public class ContributionMetadataStub : IModule, IContribution
{
    public string Name { get; set; } = "Example module";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string FilePath { get; set; } = "module.json";
    public string? DiagramFormat { get; set; }
    public string? FileExtension { get; set; }
    public string? SqlDialect { get; set; }
    public string Id { get; set; } = "";
    public ContributionTypeEnum? Type { get; set; }
    public string Label { get; set; } = "";
}

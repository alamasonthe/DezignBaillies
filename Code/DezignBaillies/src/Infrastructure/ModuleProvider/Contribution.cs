using DezignBaillies.Contracts.Contributions;

namespace ModuleProvider;

internal class Contribution : IContribution
{
    public string Id { get; set; } = string.Empty;
    public ContributionTypeEnum? Type { get; set; }
    public string? DiagramFormat { get; set; }
    public string? FileExtension { get; set; }
    public string? SqlDialect { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

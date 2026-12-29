using DezignBaillies.Contracts.Contributions;

namespace ModuleProvider;

internal class ContributionInfo : IContributionInfo
{
    public string Id { get; set; } = string.Empty;
    public ContributionTypeEnum? Type { get; set; }
    public string? Format { get; set; }
    public string? FileExtension { get; set; }
    public string? Dialect { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

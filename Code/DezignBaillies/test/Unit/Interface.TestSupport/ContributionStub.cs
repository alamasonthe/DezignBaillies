using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Modules;

namespace TestSupport;

public class ContributionStub : IContribution
{
    public string Id { get; set; } = "";
    public ContributionTypeEnum? Type { get; set; }
    public string? DiagramFormat { get; set; }
    public string? FileExtension { get; set; }
    public string? SqlDialect { get; set; }
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public ContributionLoadStatusEnum Status { get; set; }
    public object? Instance { get; set; }
    public string? ErrorMessage { get; set; }
}

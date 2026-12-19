using DezignBaillies.Contracts.Contributions;

namespace DezignBaillies.Application.Modules;

public class ContributionRequirement : IContributionRequirement
{
    public ContributionTypeEnum Type { get; set; }
    public int Minimum { get; set; }
    public int? Maximum { get; set; }
}

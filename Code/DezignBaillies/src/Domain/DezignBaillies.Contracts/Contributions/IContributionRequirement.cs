namespace DezignBaillies.Contracts.Contributions;

public interface IContributionRequirement
{
    ContributionTypeEnum Type { get; set; }
    int Minimum { get; set; }
    int? Maximum { get; set; }
}

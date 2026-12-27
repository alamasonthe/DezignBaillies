namespace DezignBaillies.Contracts.Contributions;

public interface IContributionInfo
{
    string Label { get; set; }
    string Description { get; set; }
    IList<InterfaceTypeEnum> SupportedInterfaceTypes { get; set; }
}

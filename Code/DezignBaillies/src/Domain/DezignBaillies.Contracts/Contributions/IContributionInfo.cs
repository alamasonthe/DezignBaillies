namespace DezignBaillies.Contracts.Contributions;

public interface IContributionInfo
{
    string Id { get; set; }

    // Null when the manifest declares a type the application does not know.
    ContributionTypeEnum? Type { get; set; }

    string Label { get; set; }
    string Description { get; set; }
    IList<InterfaceTypeEnum> SupportedInterfaceTypes { get; set; }
}

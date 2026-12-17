namespace DezignBaillies.Contracts.Contributions.Type;

public interface IConnectionPage
{
    IContributionInfo Info { get; set; }
    InterfaceTypeEnum InterfaceType { get; set; }
    string? ConnectionSettingsJson { get; set; }
}

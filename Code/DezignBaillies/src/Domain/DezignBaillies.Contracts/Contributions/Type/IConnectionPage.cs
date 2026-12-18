namespace DezignBaillies.Contracts.Contributions.Type;

public interface IConnectionPage : IContribution
{
    InterfaceTypeEnum InterfaceType { get; set; }
    string? ConnectionSettingsJson { get; set; }
}

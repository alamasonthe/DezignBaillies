namespace DezignBaillies.Contracts.Contributions.Type;

public interface IConnectionPage
{
    InterfaceTypeEnum InterfaceType { get; set; }
    string? ConnectionSettingsJson { get; set; }
}

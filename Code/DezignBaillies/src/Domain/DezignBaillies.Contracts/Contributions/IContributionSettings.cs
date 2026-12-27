namespace DezignBaillies.Contracts.Contributions;

public interface IContributionSettings
{
    object? GetSettingsPage(InterfaceTypeEnum interfaceType, string settingsJson);
}

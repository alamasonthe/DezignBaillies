namespace DezignBaillies.Contracts.Contributions;

public interface IContributionSettings
{
    object? GetSettingsPage(string settingsJson);
}

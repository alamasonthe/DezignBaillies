namespace DezignBaillies.Contracts.Databases;

public interface IConnectionSettings
{
    string ContributionId { get; set; }
    string ConnectionSettingsJson { get; set; }
}

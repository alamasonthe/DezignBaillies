namespace DezignBaillies.Contracts.Databases;

public interface IConnectionSettings
{
    string ModuleName { get; set; }
    string ConnectionSettingsJson { get; set; }
}

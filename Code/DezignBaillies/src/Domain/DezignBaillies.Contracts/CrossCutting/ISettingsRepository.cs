namespace DezignBaillies.Contracts.CrossCutting;

public interface ISettingsRepository
{
    Task<string?> GetSetting(string key);
    Task<string?> GetSetting(string moduleName, string key);

    Task<bool> SaveSetting(string key, string value);
    Task<bool> SaveSetting(string moduleName, string key, string value);

    Task<string?> GetJsonSectionSettings(string sectionName);
    Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload);
}

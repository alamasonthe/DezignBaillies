using CrossCutting = DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Interfaces;

namespace DezignBaillies.Application.Services;

public class SettingsService : ISettingsService
{
    private CrossCutting.ISettingsService Settings { get; set; }

    public SettingsService(CrossCutting.ISettingsService settings)
    {
        Settings = settings;
    }

    public Task<string?> GetSetting(string key)
    {
        return Settings.GetSetting(key);
    }

    public Task<string?> GetSetting(string moduleName, string key)
    {
        return Settings.GetSetting(moduleName, key);
    }

    public Task<bool> SaveSetting(string key, string value)
    {
        return Settings.SaveSetting(key, value);
    }

    public Task<bool> SaveSetting(string moduleName, string key, string value)
    {
        return Settings.SaveSetting(moduleName, key, value);
    }

    public Task<string?> GetJsonSectionSettings(string sectionName)
    {
        return Settings.GetJsonSectionSettings(sectionName);
    }

    public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload)
    {
        return Settings.SaveJsonSectionSettings(sectionName, jsonPayload);
    }
}

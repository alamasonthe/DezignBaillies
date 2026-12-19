using DezignBaillies.Contracts.CrossCutting;
using System.Diagnostics;
using System.Reflection;

namespace SettingsJson;

public class SettingsService : ISettingsService
{
    private string ApplicationName { get; set; } =
        Assembly.GetEntryAssembly()?.GetName().Name ?? Process.GetCurrentProcess().ProcessName;

    private SettingsFileStorage Storage { get; set; }

    public string SettingsFilePath => Storage.SettingsFilePath;

    public SettingsService() : this(string.Empty)
    {
    }

    public SettingsService(string settingsFilePath)
    {
        Storage = new SettingsFileStorage(ApplicationName, settingsFilePath);
    }

    public async Task<string?> GetJsonSectionSettings(string sectionName)
    {
        var defaults = await SettingsFileStorage.ReadDefaultsAsync();
        var custom = await Storage.ReadCustomAsync();
        return SettingsJsonProcessor.GetSection(defaults, custom, sectionName);
    }

    public async Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload)
    {
        var custom = await Storage.ReadCustomAsync();
        return await SaveAsync(SettingsJsonProcessor.SetSection(custom, sectionName, jsonPayload));
    }

    public async Task<string?> GetSetting(string moduleName, string key)
    {
        var defaults = await SettingsFileStorage.ReadDefaultsAsync();
        var custom = await Storage.ReadCustomAsync();
        var value = SettingsJsonProcessor.GetSetting(defaults, custom, moduleName, key);
        return key == "DatabasePath" && value is not null
            ? Environment.ExpandEnvironmentVariables(value)
            : value;
    }

    public Task<string?> GetSetting(string key)
    {
        return GetSetting(ApplicationName, key);
    }

    public async Task<bool> SaveSetting(string moduleName, string key, string value)
    {
        var custom = await Storage.ReadCustomAsync();
        return await SaveAsync(SettingsJsonProcessor.SetSetting(custom, moduleName, key, value));
    }

    public Task<bool> SaveSetting(string key, string value)
    {
        return SaveSetting(ApplicationName, key, value);
    }

    private async Task<bool> SaveAsync(string? updated)
    {
        if (updated is null)
        {
            return false;
        }

        await Storage.WriteCustomAsync(updated);
        return true;
    }
}

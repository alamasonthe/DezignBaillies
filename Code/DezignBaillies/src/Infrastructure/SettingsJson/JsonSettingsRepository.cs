using DezignBaillies.Contracts.CrossCutting;
using System.Diagnostics;
using System.Reflection;

namespace SettingsJson;

public class JsonSettingsRepository : ISettingsRepository
{
    private string ApplicationName { get; set; } =
        Assembly.GetEntryAssembly()?.GetName().Name ?? Process.GetCurrentProcess().ProcessName;

    private SettingsFile SettingsFile { get; set; }

    public string SettingsFilePath => SettingsFile.SettingsFilePath;

    public JsonSettingsRepository() : this(string.Empty)
    {
    }

    public JsonSettingsRepository(string settingsFilePath)
    {
        SettingsFile = new SettingsFile(ApplicationName, settingsFilePath);
    }

    public async Task<string?> GetJsonSectionSettings(string sectionName)
    {
        var defaults = await SettingsFile.ReadDefaultsAsync();
        var custom = await SettingsFile.ReadCustomAsync();
        return SettingsJsonProcessor.GetSection(defaults, custom, sectionName);
    }

    public async Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload)
    {
        var custom = await SettingsFile.ReadCustomAsync();
        return await SaveAsync(SettingsJsonProcessor.SetSection(custom, sectionName, jsonPayload));
    }

    public async Task<string?> GetSetting(string moduleName, string key)
    {
        var defaults = await SettingsFile.ReadDefaultsAsync();
        var custom = await SettingsFile.ReadCustomAsync();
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
        var custom = await SettingsFile.ReadCustomAsync();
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

        await SettingsFile.WriteCustomAsync(updated);
        return true;
    }
}

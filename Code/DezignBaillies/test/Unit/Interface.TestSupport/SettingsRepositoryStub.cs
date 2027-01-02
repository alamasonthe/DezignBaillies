using DezignBaillies.Contracts.CrossCutting;

namespace TestSupport;

public class SettingsRepositoryStub : ISettingsRepository
{
    public IList<string> Writes { get; set; } = [];
    public IDictionary<string, string> Values { get; set; } = new Dictionary<string, string>();

    public Task<string?> GetSetting(string key) =>
        Task.FromResult<string?>(Values.TryGetValue(key, out var value) ? value : key == "Theme" ? "Light" : "old.db");

    public Task<string?> GetSetting(string moduleName, string key) => throw new NotSupportedException();

    public Task<bool> SaveSetting(string key, string value)
    {
        Writes.Add(key);
        if (key != "Theme")
            Values[key] = value;
        return Task.FromResult(key != "Theme");
    }

    public Task<bool> SaveSetting(string moduleName, string key, string value) => throw new NotSupportedException();
    public Task<string?> GetJsonSectionSettings(string sectionName) => throw new NotSupportedException();
    public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload) => throw new NotSupportedException();
}

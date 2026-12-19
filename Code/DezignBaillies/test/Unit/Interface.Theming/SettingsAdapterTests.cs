using DezignBaillies.Adapters;
using DezignBaillies.Contracts.CrossCutting;
using Xunit;

namespace Unit;

public class SettingsAdapterTests
{
    [Fact]
    public async Task SaveChangesSkipsUnchangedValuesAndKeepsSuccessfulWrites()
    {
        var storage = new SettingsStub();
        var adapter = new SettingsAdapter(storage);
        var path = await adapter.LoadDatabasePathAsync();
        var theme = await adapter.LoadThemeAsync();
        Assert.Equal("Light", theme.Value);
        Assert.Null(await adapter.SaveChangesAsync([path, theme]));
        Assert.Empty(storage.Writes);

        path.Value = "new.db";
        theme.Value = "Dark";
        Assert.Same(theme, await adapter.SaveChangesAsync([path, theme]));
        Assert.Equal("new.db", path.InitialValue);
        Assert.Equal("Light", theme.InitialValue);
        Assert.Same(theme, await adapter.SaveChangesAsync([path, theme]));
        Assert.Equal(["DatabasePath", "Theme", "Theme"], storage.Writes);
    }

    internal class SettingsStub : ISettingsService
    {
        public IList<string> Writes { get; set; } = [];

        public Task<string?> GetSetting(string key) =>
            Task.FromResult<string?>(key == "Theme" ? "Light" : "old.db");

        public Task<string?> GetSetting(string moduleName, string key) => throw new NotSupportedException();

        public Task<bool> SaveSetting(string key, string value)
        {
            Writes.Add(key);
            return Task.FromResult(key != "Theme");
        }

        public Task<bool> SaveSetting(string moduleName, string key, string value) => throw new NotSupportedException();
        public Task<string?> GetJsonSectionSettings(string sectionName) => throw new NotSupportedException();
        public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload) => throw new NotSupportedException();
    }
}

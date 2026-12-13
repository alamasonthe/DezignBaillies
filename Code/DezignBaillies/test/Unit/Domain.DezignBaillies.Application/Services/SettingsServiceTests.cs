using DezignBaillies.Application.Services;
using DezignBaillies.Contracts.Interfaces;
using CrossCutting = DezignBaillies.Contracts.CrossCutting;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SettingsServiceTests
{
    private ISettingsService Service { get; set; } = new SettingsService(new SettingsStub());

    [Fact]
    public async Task GetSetting_ForwardsKey()
    {
        Assert.Equal("dark", await Service.GetSetting("theme"));
    }

    [Fact]
    public async Task GetSetting_ForwardsModuleAndKey()
    {
        Assert.Equal("light", await Service.GetSetting("Editor", "theme"));
    }

    [Theory]
    [InlineData("dark", true)]
    [InlineData("invalid", false)]
    public async Task SaveSetting_ReturnsStorageResult(string value, bool expected)
    {
        Assert.Equal(expected, await Service.SaveSetting("theme", value));
    }

    [Theory]
    [InlineData("light", true)]
    [InlineData("invalid", false)]
    public async Task SaveSetting_WithModule_ReturnsStorageResult(string value, bool expected)
    {
        Assert.Equal(expected, await Service.SaveSetting("Editor", "theme", value));
    }

    [Fact]
    public async Task GetJsonSectionSettings_ForwardsSectionName()
    {
        Assert.Equal("""{"size":12}""", await Service.GetJsonSectionSettings("Layout"));
        Assert.Null(await Service.GetJsonSectionSettings("Missing"));
    }

    [Theory]
    [InlineData("""{"size":12}""", true)]
    [InlineData("invalid", false)]
    public async Task SaveJsonSectionSettings_ReturnsStorageResult(string payload, bool expected)
    {
        Assert.Equal(expected, await Service.SaveJsonSectionSettings("Layout", payload));
    }

    private class SettingsStub : CrossCutting.ISettingsService
    {
        public Task<string?> GetSetting(string key) =>
            Task.FromResult(key == "theme" ? "dark" : null);

        public Task<string?> GetSetting(string moduleName, string key) =>
            Task.FromResult(moduleName == "Editor" && key == "theme" ? "light" : null);

        public Task<bool> SaveSetting(string key, string value) =>
            Task.FromResult(key == "theme" && value == "dark");

        public Task<bool> SaveSetting(string moduleName, string key, string value) =>
            Task.FromResult(moduleName == "Editor" && key == "theme" && value == "light");

        public Task<string?> GetJsonSectionSettings(string sectionName) =>
            Task.FromResult(sectionName == "Layout" ? """{"size":12}""" : null);

        public Task<bool> SaveJsonSectionSettings(string sectionName, string jsonPayload) =>
            Task.FromResult(sectionName == "Layout" && jsonPayload == """{"size":12}""");
    }
}

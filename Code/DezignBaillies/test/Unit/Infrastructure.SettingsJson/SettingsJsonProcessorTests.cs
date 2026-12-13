using System.Text.Json.Nodes;
using SettingsJson;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SettingsJsonProcessorTests
{
    #region GetJsonSectionSettings

    [Fact]
    public void GetJsonSectionSettings_MissingSection_ReturnsNull()
    {
        var defaults = """{"Other":{}}""";
        var custom = """{"Another":{}}""";

        Assert.Null(SettingsJsonProcessor.GetSection(defaults, custom, "Editor"));
    }

    [Fact]
    public void GetJsonSectionSettings_NestedObjects_MergesPropertiesRecursively()
    {
        var defaults = """{"Editor":{"font":{"size":12,"name":"Arial"}}}""";
        var custom = """{"Editor":{"font":{"size":16,"bold":true}}}""";

        var actual = SettingsJsonProcessor.GetSection(defaults, custom, "Editor");

        AssertJson("""{"font":{"size":16,"name":"Arial","bold":true}}""", actual);
    }

    [Fact]
    public void GetJsonSectionSettings_CustomArray_ReplacesEntireArray()
    {
        var defaults = """{"Editor":{"tabs":[1,2]}}""";
        var custom = """{"Editor":{"tabs":[3]}}""";

        var actual = SettingsJsonProcessor.GetSection(defaults, custom, "Editor");

        AssertJson("""{"tabs":[3]}""", actual);
    }

    [Fact]
    public void GetJsonSectionSettings_ExplicitNull_OverridesDefault()
    {
        var defaults = """{"Editor":{"theme":"dark"}}""";
        var custom = """{"Editor":{"theme":null}}""";

        var actual = SettingsJsonProcessor.GetSection(defaults, custom, "Editor");

        AssertJson("""{"theme":null}""", actual);
    }

    #endregion

    #region SaveJsonSectionSettings

    [Fact]
    public void SaveJsonSectionSettings_AddsSection()
    {
        var custom = """{"Preview":{"size":12}}""";

        var actual = SettingsJsonProcessor.SetSection(custom, "Editor", """{"theme":"dark"}""");

        AssertJson("""{"Preview":{"size":12},"Editor":{"theme":"dark"}}""", actual);
    }

    [Fact]
    public void SaveJsonSectionSettings_ReplacesSection()
    {
        var custom = """{"Editor":{"theme":"light","font":"Arial"}}""";

        var actual = SettingsJsonProcessor.SetSection(custom, "Editor", """{"theme":"dark"}""");

        AssertJson("""{"Editor":{"theme":"dark"}}""", actual);
    }

    #endregion

    #region GetSetting

    [Fact]
    public void GetSetting_SameKeyInTwoModules_ReturnsValueFromRequestedModule()
    {
        var defaults = """{"Editor":{"theme":"dark"},"Preview":{"theme":"light"}}""";

        Assert.Equal("light", SettingsJsonProcessor.GetSetting(defaults, null, "Preview", "theme"));
    }

    [Theory]
    [InlineData("Preview", "theme")]
    [InlineData("Editor", "font")]
    public void GetSetting_MissingModuleOrKey_ReturnsNull(string moduleName, string key)
    {
        var defaults = """{"Editor":{"theme":"light"}}""";

        Assert.Null(SettingsJsonProcessor.GetSetting(defaults, null, moduleName, key));
    }

    [Fact]
    public void GetSetting_EmptyStringOverride_ReturnsEmptyString()
    {
        var defaults = """{"Editor":{"theme":"light"}}""";
        var custom = """{"Editor":{"theme":""}}""";

        Assert.Equal(string.Empty, SettingsJsonProcessor.GetSetting(defaults, custom, "Editor", "theme"));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void GetSetting_NonStringOverride_ReturnsNull(string jsonValue)
    {
        var defaults = """{"Editor":{"theme":"light"}}""";
        var editor = new JsonObject { ["theme"] = JsonNode.Parse(jsonValue) };
        var settings = new JsonObject { ["Editor"] = editor };
        var custom = settings.ToJsonString();

        Assert.Null(SettingsJsonProcessor.GetSetting(defaults, custom, "Editor", "theme"));
    }

    #endregion

    #region SaveSetting

    [Theory]
    [InlineData("""{"Preview":{"theme":"light"}}""", """{"Preview":{"theme":"light"},"Editor":{"theme":"dark"}}""")]
    [InlineData("""{"Editor":{"font":"Arial"}}""", """{"Editor":{"font":"Arial","theme":"dark"}}""")]
    [InlineData("""{"Editor":{"theme":"light","font":"Arial"}}""", """{"Editor":{"theme":"dark","font":"Arial"}}""")]
    public void SaveSetting_AddsOrUpdatesOnlyRequestedKey(string initial, string expected)
    {
        var actual = SettingsJsonProcessor.SetSetting(initial, "Editor", "theme", "dark");

        AssertJson(expected, actual);
    }

    #endregion

    private static void AssertJson(string expected, string? actual)
    {
        Assert.NotNull(actual);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}, received {actual}.");
    }
}

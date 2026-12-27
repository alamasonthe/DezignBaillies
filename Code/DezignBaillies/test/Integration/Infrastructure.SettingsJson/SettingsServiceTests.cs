using DezignBaillies.Contracts.Contributions;
using System.Text.Json;
using System.Text.Json.Nodes;
using SettingsJson;
using Bootstrap;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using DezignBaillies.Contracts.CrossCutting;

namespace Integration;

[CollectionDefinition("Settings files", DisableParallelization = true)]
public class SettingsFilesCollection { }

[Collection("Settings files")]
[Trait("Nature", "Integration")]
public sealed class SettingsServiceTests : IDisposable
{
    private string DefaultPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "settings.json");
    private string CustomPath { get; set; } = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
    private string? CustomDirectory { get; set; }
    private bool CreatedDefaults { get; set; }

    public SettingsServiceTests()
    {
        Assert.False(File.Exists(DefaultPath), "The test output directory already contains settings.json.");
    }

    [Fact]
    public async Task SettingsService_SavesAndReadsApplicationModuleAndSection()
    {
        var services = new ServiceCollection();
        services.Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsService>(new SettingsService(CustomPath));
        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<ISettingsService>();

        Assert.True(await service.SaveSetting("theme", "dark"));
        Assert.True(await service.SaveSetting("Editor", "theme", "light"));
        Assert.True(await service.SaveJsonSectionSettings("Layout", """{"size":12}"""));

        Assert.Equal("dark", await service.GetSetting("theme"));
        Assert.Equal("light", await service.GetSetting("Editor", "theme"));
        Assert.Null(await service.GetSetting("Editor", "missing"));
        var section = await service.GetJsonSectionSettings("Layout");
        Assert.NotNull(section);
        Assert.Equal(12, JsonNode.Parse(section)?["size"]?.GetValue<int>());
    }

    [Fact]
    public async Task DatabasePath_ExpandsEnvironmentVariablesAfterUserOverride()
    {
        WriteDefaults("""{"Example":{"DatabasePath":"%TEMP%/default.db"}}""");
        var service = new SettingsService(CustomPath);
        var temp = Environment.GetEnvironmentVariable("TEMP") ?? "%TEMP%";

        Assert.Equal($"{temp}/default.db", await service.GetSetting("Example", "DatabasePath"));
        Assert.True(await service.SaveSetting("Example", "DatabasePath", "%TEMP%/custom.db"));
        Assert.Equal($"{temp}/custom.db", await service.GetSetting("Example", "DatabasePath"));
        Assert.True(await service.SaveSetting("DatabasePath", "%TEMP%/app.db"));
        Assert.Equal($"{temp}/app.db", await service.GetSetting("DatabasePath"));
        Assert.True(await service.SaveSetting("Label", "%TEMP%"));
        Assert.Equal("%TEMP%", await service.GetSetting("Label"));
        Assert.Contains("%TEMP%/app.db", await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken));
    }

    #region GetJsonSectionSettings

    [Fact]
    public async Task GetJsonSectionSettings_InvalidDefaultJson_PropagatesJsonException()
    {
        WriteDefaults("{");
        var service = new SettingsService(CustomPath);

        await Assert.ThrowsAnyAsync<JsonException>(() => service.GetJsonSectionSettings("Editor"));
    }

    [Fact]
    public async Task GetJsonSectionSettings_NoFiles_ReturnsNull()
    {
        var service = new SettingsService(CustomPath);

        Assert.Null(await service.GetJsonSectionSettings("Editor"));
    }

    [Fact]
    public async Task GetJsonSectionSettings_DefaultsOnly_ReturnsDefaults()
    {
        WriteDefaults("""{"Editor":{"size":12}}""");

        await AssertEditorAsync("""{"size":12}""");
    }

    [Fact]
    public async Task GetJsonSectionSettings_CustomFileOnly_ReturnsCustomSection()
    {
        await File.WriteAllTextAsync(CustomPath, """{"Editor":{"size":16}}""", TestContext.Current.CancellationToken);

        await AssertEditorAsync("""{"size":16}""");
    }

    [Fact]
    public async Task GetJsonSectionSettings_PartialOverride_PreservesOtherDefaults()
    {
        WriteDefaults("""{"Editor":{"size":12,"theme":"dark"}}""");
        await File.WriteAllTextAsync(CustomPath, """{"Editor":{"size":16}}""", TestContext.Current.CancellationToken);

        await AssertEditorAsync("""{"size":16,"theme":"dark"}""");
    }

    [Fact]
    public async Task ShippedDiagramSettings_OneUserOverride_KeepsTheOtherDefaults()
    {
        WriteDefaults(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Shipped", "settings.json"), TestContext.Current.CancellationToken));
        var service = new SettingsService(CustomPath);
        var defaults = """{"TableSpacing":80,"LinkStyle":"Orthogonal","RoundedCorners":true,"LineJumps":"Arc"}""";
        Assert.Equal(defaults, await service.GetJsonSectionSettings("drawio"));

        await File.WriteAllTextAsync(CustomPath, """{"drawio":{"TableSpacing":120}}""", TestContext.Current.CancellationToken);

        Assert.Equal(defaults.Replace("80", "120"), await service.GetJsonSectionSettings("drawio"));
    }

    [Fact]
    public async Task GetJsonSectionSettings_FileChanges_ReloadsOnNextRead()
    {
        var service = new SettingsService(CustomPath);
        WriteDefaults("""{"Editor":{"size":12}}""");
        var before = await service.GetJsonSectionSettings("Editor");

        await File.WriteAllTextAsync(CustomPath, """{"Editor":{"size":16}}""", TestContext.Current.CancellationToken);
        var after = await service.GetJsonSectionSettings("Editor");

        Assert.Equal(12, JsonNode.Parse(before!)!["size"]!.GetValue<int>());
        Assert.Equal(16, JsonNode.Parse(after!)!["size"]!.GetValue<int>());
    }

    #endregion

    #region SaveJsonSectionSettings

    [Fact]
    public async Task SaveJsonSectionSettings_CreatesCustomFile()
    {
        Assert.True(await SaveEditorAsync());

        await AssertCustomFileAsync("""{"Editor":{"theme":"dark"}}""");
    }

    [Fact]
    public async Task SaveJsonSectionSettings_PreservesDistributedSettings()
    {
        var defaults = """{"Editor":{"font":"Arial"},"Preview":{"size":12}}""";
        WriteDefaults(defaults);

        Assert.True(await SaveEditorAsync());

        Assert.Equal(defaults, await File.ReadAllTextAsync(DefaultPath, TestContext.Current.CancellationToken));
        await AssertCustomFileAsync("""{"Editor":{"theme":"dark"}}""");
    }

    [Fact]
    public async Task SaveJsonSectionSettings_InvalidPayload_PropagatesJsonException()
    {
        var original = """{"Editor":{"theme":"light"}}""";
        await File.WriteAllTextAsync(CustomPath, original, TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<JsonException>(() => SaveEditorAsync("{"));

        Assert.Equal(original, await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveJsonSectionSettings_InvalidCustomFile_PropagatesJsonException()
    {
        await File.WriteAllTextAsync(CustomPath, "{", TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<JsonException>(() => SaveEditorAsync());

        Assert.Equal("{", await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken));
    }

    private async Task<bool> SaveEditorAsync(string payload = """{"theme":"dark"}""")
    {
        var hostPath = new SettingsService().SettingsFilePath;
        Assert.False(File.Exists(hostPath), "Refusing to overwrite existing test host settings.");
        try
        {
            var service = new SettingsService(CustomPath);
            var saved = await service.SaveJsonSectionSettings("Editor", payload);
            Assert.False(File.Exists(hostPath), "The service wrote to the test host profile.");
            return saved;
        }
        finally
        {
            if (File.Exists(hostPath))
            {
                File.Delete(hostPath);
            }
        }
    }

    private async Task AssertCustomFileAsync(string expected)
    {
        var actual = await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}, received {actual}.");
    }

    #endregion

    #region GetSetting

    [Fact]
    public async Task GetSetting_CustomValue_OverridesDefault()
    {
        WriteDefaults("""{"Editor":{"theme":"light"}}""");
        await File.WriteAllTextAsync(CustomPath, """{"Editor":{"theme":"dark"}}""", TestContext.Current.CancellationToken);
        var service = new SettingsService(CustomPath);

        Assert.Equal("dark", await service.GetSetting("Editor", "theme"));
    }

    [Fact]
    public async Task GetSetting_KeyMissingFromCustomModule_ReturnsDefault()
    {
        WriteDefaults("""{"Editor":{"theme":"light","font":"Arial"}}""");
        await File.WriteAllTextAsync(CustomPath, """{"Editor":{"theme":"dark"}}""", TestContext.Current.CancellationToken);
        var service = new SettingsService(CustomPath);

        Assert.Equal("Arial", await service.GetSetting("Editor", "font"));
    }

    [Fact]
    public async Task GetSetting_WithoutModule_ReadsApplicationSection()
    {
        var appName = System.Reflection.Assembly.GetEntryAssembly()!.GetName().Name!;
        var settings = new JsonObject
        {
            ["Editor"] = new JsonObject { ["theme"] = "light" },
            [appName] = new JsonObject { ["theme"] = "dark" }
        };
        WriteDefaults(settings.ToJsonString());
        var service = new SettingsService(CustomPath);

        Assert.Equal("dark", await service.GetSetting("theme"));
    }

    [Fact]
    public async Task GetSetting_InvalidCustomJson_PropagatesJsonException()
    {
        WriteDefaults("""{"Editor":{"theme":"light"}}""");
        await File.WriteAllTextAsync(CustomPath, "{", TestContext.Current.CancellationToken);
        var service = new SettingsService(CustomPath);

        await Assert.ThrowsAnyAsync<JsonException>(() => service.GetSetting("Editor", "theme"));
    }

    #endregion

    #region SaveSetting

    [Fact]
    public async Task SaveSetting_MissingDirectory_CreatesDirectoryAndCustomFile()
    {
        CustomDirectory = CustomPath + ".d";
        CustomPath = Path.Combine(CustomDirectory, "settings.json");

        await AssertSaveAsync("""{"Editor":{"theme":"dark"}}""");
    }

    [Fact]
    public async Task SaveSetting_FirstOverride_WritesOnlyCustomValueAndPreservesDefaults()
    {
        var defaults = """{"Editor":{"theme":"light","font":"Arial"},"Preview":{"size":12}}""";
        WriteDefaults(defaults);

        await AssertSaveAsync("""{"Editor":{"theme":"dark"}}""");

        Assert.Equal(defaults, await File.ReadAllTextAsync(DefaultPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveSetting_WithoutModule_WritesApplicationSection()
    {
        var appName = System.Reflection.Assembly.GetEntryAssembly()!.GetName().Name!;
        var expected = new JsonObject { [appName] = new JsonObject { ["theme"] = "dark" } };

        await AssertSaveAsync(expected.ToJsonString(), useApplicationSection: true);
    }

    [Fact]
    public async Task SaveSetting_InvalidCustomJson_PropagatesJsonExceptionAndPreservesFile()
    {
        await File.WriteAllTextAsync(CustomPath, "{", TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<JsonException>(() => SaveThemeAsync());

        Assert.Equal("{", await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken));
    }

    private async Task AssertSaveAsync(string expected, bool useApplicationSection = false)
    {
        Assert.True(await SaveThemeAsync(useApplicationSection));
        Assert.True(File.Exists(CustomPath), "The custom settings file was not created.");
        var actual = await File.ReadAllTextAsync(CustomPath, TestContext.Current.CancellationToken);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}, received {actual}.");
    }

    private async Task<bool> SaveThemeAsync(bool useApplicationSection = false)
    {
        var service = new SettingsService(CustomPath);
        var hostPath = new SettingsService().SettingsFilePath;
        Assert.False(File.Exists(hostPath), "Refusing to overwrite existing test host settings.");
        try
        {
            var saved = useApplicationSection
                ? await service.SaveSetting("theme", "dark")
                : await service.SaveSetting("Editor", "theme", "dark");
            Assert.False(File.Exists(hostPath), "SaveSetting wrote to the test host profile instead of the custom path.");
            return saved;
        }
        finally
        {
            if (File.Exists(hostPath))
            {
                File.Delete(hostPath);
            }
        }
    }

    #endregion

    private void WriteDefaults(string json)
    {
        using var stream = File.Open(DefaultPath, FileMode.CreateNew, FileAccess.Write);
        CreatedDefaults = true;
        using var writer = new StreamWriter(stream);
        writer.Write(json);
    }

    private async Task AssertEditorAsync(string expected)
    {
        var actual = await new SettingsService(CustomPath).GetJsonSectionSettings("Editor");

        Assert.NotNull(actual);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}, received {actual}.");
    }

    public void Dispose()
    {
        if (CreatedDefaults)
        {
            File.Delete(DefaultPath);
        }

        if (File.Exists(CustomPath))
        {
            File.Delete(CustomPath);
        }

        if (Directory.Exists(CustomDirectory))
        {
            Directory.Delete(CustomDirectory);
        }

        GC.SuppressFinalize(this);
    }
}

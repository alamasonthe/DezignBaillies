using System.Text.Json.Nodes;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Export;
using ExportToFile;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class JsonConnectionsExportTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;
    private EntityFactory Factory { get; set; } = new();
    private IExportService Service { get; set; } = new ExportService(TimeProvider.System);

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public async Task SingleConnectionContainsOnlyPortableFieldsAndTheOriginalPassword()
    {
        var path = Path.Combine(Folder, "missing", "Été.json");
        var settings = Factory.CreateConnectionSettings("sqlserver.database-analysis",
            """{"Password":"été\"\\\n🔑","Server":"localhost","ConnectTimeout":15}""");
        var database = Factory.CreateDatabase(42, "Été", "Sales & orders", settings, DateTimeOffset.UtcNow);
        database.LastOpenedAt = DateTimeOffset.UtcNow;

        var actual = await ExportAsync([database], path);

        var expected = JsonNode.Parse("""
            {
              "version": 1,
              "connections": [{
                "name": "Été",
                "description": "Sales & orders",
                "contributionId": "sqlserver.database-analysis",
                "settings": { "Password": "été\"\\\n🔑", "Server": "localhost", "ConnectTimeout": 15 }
              }]
            }
            """);
        Assert.True(JsonNode.DeepEquals(expected, actual));
    }

    [Fact]
    public async Task MixedModulesKeepTheirSettingsAndOrderWhenReplacingAnExistingFile()
    {
        var path = Path.Combine(Folder, "connections.json");
        await File.WriteAllTextAsync(path, "previous export", TestContext.Current.CancellationToken);
        IList<IDatabase> databases =
        [
            CreateDatabase("Sales", "sqlserver.database-analysis", """{"Password":"test","TrustServerCertificate":false}"""),
            CreateDatabase("Billing", "postgresql.database-analysis", """{"Port":5432,"Extra":[true,null,{"Key":"Value"}]}"""),
            CreateDatabase("Local", "sqlite.database-analysis", """{"DatabaseFilePath":"C:\\Données\\été.db"}""")
        ];

        var file = await ExportAsync(databases, path);

        var connections = file["connections"]!.AsArray();
        Assert.Equal(databases.Count, connections.Count);
        for (var index = 0; index < databases.Count; index++)
        {
            var source = databases[index];
            var actual = connections[index]!.AsObject();
            Assert.Equal(source.Name, actual["name"]!.GetValue<string>());
            Assert.True(actual.ContainsKey("description"));
            Assert.Null(actual["description"]);
            Assert.Equal(source.ConnectionSettings!.ContributionId, actual["contributionId"]!.GetValue<string>());
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source.ConnectionSettings.ConnectionSettingsJson!), actual["settings"]));
        }
        Assert.Single(Directory.GetFiles(Folder));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{")]
    public async Task UnreadableSecondConnectionLeavesPreviousExportIntact(string? json)
    {
        var path = Path.Combine(Folder, "connections.json");
        var first = CreateDatabase("First", "module", """{"Password":"test"}""");
        await ExportAsync([CreateDatabase("Previous", "module", "{}")], path);
        var previous = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        var second = CreateDatabase("Second", "module", json);

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => ExportAsync([first, second], path));

        Assert.Contains("Second", error.Message);
        Assert.Equal(previous, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(Folder));
    }

    private IDatabase CreateDatabase(string name, string contributionId, string? json) =>
        Factory.CreateDatabase(null, name, null, Factory.CreateConnectionSettings(contributionId, json), null);

    private async Task<JsonNode> ExportAsync(IList<IDatabase> databases, string path)
    {
        Assert.True(await Service.ExportAsync(databases, ExportFormatEnum.Json, path));
        return JsonNode.Parse(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken))!;
    }
}

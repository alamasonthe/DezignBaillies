using System.Text.Json;
using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Export;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class StoredJsonConnectionsExportTests : IDisposable
{
    private string Folder { get; set; } = Directory.CreateTempSubdirectory("DezignBaillies_").FullName;

    public void Dispose() => Directory.Delete(Folder, true);

    [Fact]
    public async Task ProtectedSettingsAreExportedInPlainTextAfterRestart()
    {
        var databasePath = Path.Combine(Folder, "application.db");
        var exportPath = Path.Combine(Folder, "connections.json");
        var token = TestContext.Current.CancellationToken;
        using (var services = CreateServices(databasePath))
        {
            Assert.Null(await services.GetRequiredService<IApplicationStorage>().PrepareAsync());
            var factory = services.GetRequiredService<IEntityFactory>();
            var settings = factory.CreateConnectionSettings("postgresql.database-analysis",
                """{"Password":"FictionalExportPassword","Port":5432}""");
            var database = factory.CreateDatabase(null, "Sales", null, settings, null);
            Assert.True(await services.GetRequiredService<IDatabaseRepository>().AddAsync(database));
        }

        using (var restarted = CreateServices(databasePath))
        {
            Assert.Null(await restarted.GetRequiredService<IApplicationStorage>().PrepareAsync());
            var databases = await restarted.GetRequiredService<IDatabaseService>().GetAllAsync();
            var exporter = restarted.GetRequiredService<IExportService>();
            Assert.True(await exporter.ExportAsync(databases, ExportFormatEnum.Json, exportPath));
        }

        using var file = JsonDocument.Parse(await File.ReadAllBytesAsync(exportPath, token));
        var connection = Assert.Single(file.RootElement.GetProperty("connections").EnumerateArray());
        Assert.Equal("FictionalExportPassword", connection.GetProperty("settings").GetProperty("Password").GetString());
        Assert.DoesNotContain("FictionalExportPassword", await File.ReadAllTextAsync(databasePath, token));
    }

    private static ServiceProvider CreateServices(string path)
    {
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsRepository>(new TestSettings { DatabasePath = path });
        services.AddSingleton<ILogger, TestLogger>();
        return services.BuildServiceProvider();
    }
}

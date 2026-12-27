using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using Bootstrap;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.Shared;
using DezignBaillies.Contracts.Databases;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.Loader;
using Xunit;
using DezignBaillies.Contracts.Contributions;

namespace Integration;

[CollectionDefinition("WPF", DisableParallelization = true)]
public class WpfCollection { }

[Collection("WPF")]
[Trait("Nature", "Integration")]
public class ModuleLoadingTests
{
    [Fact]
    public async Task ModuleServicesHandleMissingOptionalContributions()
    {
        using var provider = new ServiceCollection().Initialize().BuildServiceProvider();
        var catalog = await provider.InitializeModulesAsync();
        var sqlite = Assert.Single(catalog.Modules, m => m.Info.Name == "SQLite 3.x");
        var settings = provider.GetRequiredService<IModuleSettingsService>();
        var generation = provider.GetRequiredService<IDiagramGenerationService>();
        var visualization = provider.GetRequiredService<IDiagramVisualizationService>();
        Assert.Null(settings.GetSettingsPage(sqlite, InterfaceTypeEnum.Wpf));
        Assert.Null(await visualization.GetViewerAsync(sqlite, "diagram", InterfaceTypeEnum.Wpf));
        var factory = provider.GetRequiredService<DezignBaillies.Contracts.IEntityFactory>();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await generation.BuildAsync(sqlite, factory.CreateDatabaseStructure([])));
    }

    [Fact]
    public async Task SQLiteLoadsContributionsAndCreatesPagesOnDemand()
    {
        using var provider = new ServiceCollection().Initialize().BuildServiceProvider();
        var catalog = await provider.InitializeModulesAsync();
        Assert.Same(catalog, provider.GetRequiredService<IModuleCatalog>());
        var sqlite = Assert.Single(catalog.Modules, m => m.Info.Name == "SQLite 3.x");
        var service = provider.GetRequiredService<ICatalogService>();
        var extractor = Assert.Single(service.GetContributions<IDatabaseSchemaExtractor>(), sqlite.Contributions.Contains);
        var page = Assert.Single(service.GetContributions<IConnectionPage>(), sqlite.Contributions.Contains);
        var context = AssemblyLoadContext.GetLoadContext(extractor.ImplementationType.Assembly);
        Assert.NotNull(context);
        Assert.NotSame(AssemblyLoadContext.Default, context);
        Assert.Same(context, AssemblyLoadContext.GetLoadContext(page.ImplementationType.Assembly));

        var dbService = provider.GetRequiredService<IDbProviderService>();
        var settings = new DezignBaillies.Application.Databases.ConnectionSettings
        {
            ModuleName = sqlite.Info.Name,
            ConnectionSettingsJson = "{"
        };
        Assert.False((await dbService.TryConnectionAsync(settings)).Success);
        settings.ConnectionSettingsJson = """{"DatabaseFilePath":":memory:"}""";
        var valid = await dbService.TryConnectionAsync(settings);
        Assert.True(valid.Success);
        Assert.Null(valid.ErrorMessage);
        settings.ConnectionSettingsJson = System.Text.Json.JsonSerializer.Serialize(new { DatabaseFilePath = GetType().Assembly.Location });
        var failed = await dbService.TryConnectionAsync(settings);
        Assert.False(failed.Success);
        Assert.False(string.IsNullOrWhiteSpace(failed.ErrorMessage));

        var structure = await extractor.ExecuteAsync<IDatabaseSchemaExtractor, IDatabaseStructure>(
            instance => instance.ExtractAsync("""{"DatabaseFilePath":":memory:"}"""));
        var schema = Assert.Single(structure.Schemas);
        Assert.Equal("main", schema.Name);
        Assert.Empty(schema.Tables);

        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var first = service.ResolvePage<IConnectionPage>(sqlite, InterfaceTypeEnum.Wpf);
                Assert.NotNull(first);
                Assert.Equal(InterfaceTypeEnum.Wpf, first.InterfaceType);
                Assert.IsNotAssignableFrom<System.Windows.Controls.UserControl>(first);
                first.ConnectionSettingsJson = """{"DatabaseFilePath":"existing.db"}""";
                var view = Assert.IsAssignableFrom<System.Windows.Controls.UserControl>(first.GetConnectionPage());
                var path = Assert.IsType<System.Windows.Controls.TextBox>(view.FindName("FilePath"));
                Assert.Equal("existing.db", path.Text);
                path.Text = "edited.db";
                Assert.Equal("""{"DatabaseFilePath":"edited.db"}""", first.ConnectionSettingsJson);
                Assert.Same(view, first.GetConnectionPage());
                var second = service.ResolvePage<IConnectionPage>(sqlite, InterfaceTypeEnum.Wpf);
                Assert.NotNull(second);
                Assert.NotSame(first, second);
                Assert.Null(second.ConnectionSettingsJson);
                Assert.NotSame(view, second.GetConnectionPage());
                result.SetResult();
            }
            catch (Exception error)
            {
                result.SetException(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task;
    }
}

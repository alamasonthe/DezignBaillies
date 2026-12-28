using System.Runtime.Loader;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Threading;
using Bootstrap;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Contracts.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.ModuleFeatures.DiagramVisualization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Integration;

[CollectionDefinition("WPF", DisableParallelization = true)]
public class WpfCollection { }

[Collection("WPF")]
[Trait("Nature", "Integration")]
public class ModuleLoadingTests
{
    private string SQLiteId { get; set; } = "sqlite.database-analysis";

    [Fact]
    public async Task ModuleServicesHandleMissingContributions()
    {
        using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
        await provider.InitializeModulesAsync();
        var generation = provider.GetRequiredService<IDiagramGenerationService>();
        var visualization = provider.GetRequiredService<IDiagramVisualizationService>();
        var factory = provider.GetRequiredService<IEntityFactory>();

        Assert.Null(await visualization.GetViewerAsync(SQLiteId, "diagram"));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await generation.GenerateDiagramAsync(SQLiteId, new DiagramContent { Structure = factory.CreateDatabaseStructure([]) }, new DiagramOptions()));
    }

    [Fact]
    public async Task SQLiteLoadsItsContributionAndCreatesPagesOnDemand()
    {
        using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
        await provider.InitializeModulesAsync();
        var entry = provider.GetRequiredService<IFeatureCatalog>().DatabaseAnalyses[SQLiteId];
        Assert.Equal("SQLite 3.x", entry.ModuleInfo.Name);
        var context = AssemblyLoadContext.GetLoadContext(entry.Instance.GetType().Assembly);
        Assert.NotNull(context);
        Assert.NotSame(AssemblyLoadContext.Default, context);

        var service = provider.GetRequiredService<IDatabaseAnalysisService>();
        var settings = service.CreateConnectionSettings(SQLiteId);
        settings.ConnectionSettingsJson = "{";
        Assert.False((await service.TryConnectionAsync(settings)).Success);
        settings.ConnectionSettingsJson = """{"DatabaseFilePath":":memory:"}""";
        var valid = await service.TryConnectionAsync(settings);
        Assert.True(valid.Success);
        Assert.Null(valid.ErrorMessage);

        var schema = Assert.Single((await service.ExtractStructureAsync(settings)).Schemas);
        Assert.Equal("main", schema.Name);
        Assert.Empty(schema.Tables);

        settings.ConnectionSettingsJson = JsonSerializer.Serialize(new { DatabaseFilePath = GetType().Assembly.Location });
        var failed = await service.TryConnectionAsync(settings);
        Assert.False(failed.Success);
        Assert.False(string.IsNullOrWhiteSpace(failed.ErrorMessage));

        settings.ConnectionSettingsJson = """{"DatabaseFilePath":"existing.db"}""";
        await RunOnUiThreadAsync(() =>
        {
            var first = Assert.IsAssignableFrom<UserControl>(service.GetConnectionPage(settings, new DatabaseNaming([])));
            Assert.Same(context, AssemblyLoadContext.GetLoadContext(first.GetType().Assembly));
            var path = Assert.IsType<TextBox>(first.FindName("FilePath"));
            // WPF applies bindings through the dispatcher queue.
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            Assert.Equal("existing.db", path.Text);
            Assert.NotSame(first, service.GetConnectionPage(settings, new DatabaseNaming([])));
        });
    }

    [Fact]
    public async Task ConnectionPageStillOpensAfterMemoryIsCollected()
    {
        using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
        await provider.InitializeModulesAsync();

        // The page assembly is loaded on first use, long after startup.
        // Yield leaves the call stack of the loading, which would keep the module context alive.
        await Task.Yield();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var service = provider.GetRequiredService<IDatabaseAnalysisService>();
        var settings = service.CreateConnectionSettings(SQLiteId);
        await RunOnUiThreadAsync(() =>
            Assert.IsAssignableFrom<UserControl>(service.GetConnectionPage(settings, new DatabaseNaming([]))));
    }

    private static Task RunOnUiThreadAsync(Action action)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                result.SetResult();
            }
            catch (Exception error)
            {
                result.SetException(error);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }
}

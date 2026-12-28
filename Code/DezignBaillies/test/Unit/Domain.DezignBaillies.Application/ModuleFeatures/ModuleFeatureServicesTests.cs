using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Catalog;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ModuleFeatureServicesTests
{
    private FeatureCatalog Catalog { get; set; } = new();

    [Fact]
    public async Task DatabaseAnalysisServiceUsesTheSelectedContribution()
    {
        var selected = new TestDatabaseAnalysis { Structure = new DatabaseStructure() };
        Add(Catalog.DatabaseAnalyses, "other", new TestDatabaseAnalysis());
        Add(Catalog.DatabaseAnalyses, "selected", selected);
        var service = new DatabaseAnalysisService(Catalog);

        var settings = service.CreateConnectionSettings("selected");
        Assert.Equal("selected", settings.ContributionId);
        Assert.Equal("{}", settings.ConnectionSettingsJson);
        Assert.True((await service.TryConnectionAsync(settings)).Success);
        Assert.Equal("{}", selected.ReceivedSettings);
        var naming = new DatabaseNaming([]);
        Assert.Same(selected.Page, service.GetConnectionPage(settings, naming));
        Assert.Same(naming, selected.ReceivedNaming);
        Assert.Same(selected.Structure, await service.ExtractStructureAsync(settings));
    }

    [Fact]
    public async Task DatabaseAnalysisServiceReportsAnUnavailableContribution()
    {
        var service = new DatabaseAnalysisService(Catalog);
        var settings = new ConnectionSettings { ContributionId = "missing", ConnectionSettingsJson = "{}" };

        Assert.Throws<InvalidOperationException>(() => service.CreateConnectionSettings("missing"));
        Assert.Null(service.GetConnectionPage(settings, new DatabaseNaming([])));
        var result = await service.TryConnectionAsync(settings);
        Assert.False(result.Success);
        Assert.Contains("missing", result.ErrorMessage);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ExtractStructureAsync(settings));
    }

    [Fact]
    public async Task DiagramGenerationServiceUsesTheSelectedContribution()
    {
        var other = new TestDiagramGeneration();
        var selected = new TestDiagramGeneration();
        Add(Catalog.DiagramGenerators, "other", other);
        Add(Catalog.DiagramGenerators, "selected", selected);
        var service = new DiagramGenerationService(Catalog, new TestSettingsService());
        var structure = new DatabaseStructure();

        Assert.Equal("diagram", await service.GenerateDiagramAsync("selected", new DiagramContent { Structure = structure }, new DiagramOptions()));
        Assert.Equal("{}", selected.ReceivedSettings);
        Assert.Same(structure, selected.ReceivedStructure);
        Assert.Null(other.ReceivedStructure);
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.GenerateDiagramAsync("missing", new DiagramContent { Structure = structure }, new DiagramOptions()));
    }

    [Fact]
    public async Task GeneratorsOfTheSameFormatReceiveTheSameSettings()
    {
        var first = new TestDiagramGeneration();
        var second = new TestDiagramGeneration();
        var other = new TestDiagramGeneration();
        Add(Catalog.DiagramGenerators, "first-engine", first, "drawio");
        Add(Catalog.DiagramGenerators, "second-engine", second, "drawio");
        Add(Catalog.DiagramGenerators, "other-format", other, "mermaid");
        var json = "{\"TableSpacing\":80}";
        var service = new DiagramGenerationService(Catalog, new TestSettingsService { Sections = { ["drawio"] = json } });

        foreach (var id in Catalog.DiagramGenerators.Keys)
            await service.GenerateDiagramAsync(id, new DiagramContent { Structure = new DatabaseStructure() }, new DiagramOptions());

        Assert.Equal(json, first.ReceivedSettings);
        Assert.Equal(json, second.ReceivedSettings);
        Assert.Equal("{}", other.ReceivedSettings);
    }

    [Fact]
    public async Task DiagramVisualizationServiceUsesTheSelectedContribution()
    {
        var viewer = new TestDiagramVisualization();
        Add(Catalog.DiagramViewers, "viewer", viewer);
        var service = new DiagramVisualizationService(Catalog);

        Assert.Null(await service.GetViewerAsync("missing", "diagram"));
        Assert.Same(viewer.View, await service.GetViewerAsync("viewer", "diagram"));
        Assert.Equal("diagram", viewer.ReceivedDiagram);
    }

    private static void Add<T>(IDictionary<string, ICatalogEntry<T>> entries, string id, T instance, string format = "test")
    {
        entries.Add(id, new CatalogEntry<T>
        {
            ModuleInfo = new TestModuleInfo(),
            ContributionInfo = new TestContributionInfo { Id = id, Format = format },
            Instance = instance
        });
    }
}

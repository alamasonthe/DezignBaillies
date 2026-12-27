using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DatabaseAnalysis;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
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
        Assert.Null(settings.Id);
        Assert.Empty(settings.Name);
        Assert.Equal("{}", settings.ConnectionSettingsJson);
        Assert.True((await service.TryConnectionAsync(settings)).Success);
        Assert.Equal("{}", selected.ReceivedSettings);
        Assert.Same(selected.Page, service.GetConnectionPage(settings, InterfaceTypeEnum.Wpf));
        Assert.Same(selected.Structure, await service.ExtractStructureAsync(settings));
    }

    [Fact]
    public async Task DatabaseAnalysisServiceReportsAnUnavailableContribution()
    {
        var service = new DatabaseAnalysisService(Catalog);
        var settings = new ConnectionSettings { ContributionId = "missing", ConnectionSettingsJson = "{}" };

        Assert.Throws<InvalidOperationException>(() => service.CreateConnectionSettings("missing"));
        Assert.Null(service.GetConnectionPage(settings, InterfaceTypeEnum.Wpf));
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
        var service = new DiagramGenerationService(Catalog);
        var structure = new DatabaseStructure();

        Assert.Equal("diagram", await service.GenerateDiagramAsync("selected", structure));
        Assert.Same(structure, selected.ReceivedStructure);
        Assert.Null(other.ReceivedStructure);
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.GenerateDiagramAsync("missing", structure));
    }

    [Fact]
    public async Task DiagramVisualizationServiceUsesTheSelectedContributionAndInterface()
    {
        var viewer = new TestDiagramVisualization();
        Add(Catalog.DiagramViewers, "viewer", viewer);
        var service = new DiagramVisualizationService(Catalog);

        Assert.Null(await service.GetViewerAsync("missing", "diagram", InterfaceTypeEnum.Wpf));
        Assert.Null(await service.GetViewerAsync("viewer", "diagram", (InterfaceTypeEnum)999));
        Assert.Null(viewer.ReceivedDiagram);
        Assert.Same(viewer.View, await service.GetViewerAsync("viewer", "diagram", InterfaceTypeEnum.Wpf));
        Assert.Equal("diagram", viewer.ReceivedDiagram);
    }

    private static void Add<T>(IDictionary<string, ICatalogEntry<T>> entries, string id, T instance)
    {
        entries.Add(id, new CatalogEntry<T>
        {
            ModuleInfo = new TestModuleInfo(),
            ContributionInfo = new TestContributionInfo { Id = id },
            Instance = instance
        });
    }
}

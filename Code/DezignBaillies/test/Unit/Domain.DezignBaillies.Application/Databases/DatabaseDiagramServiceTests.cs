using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Application.ModuleFeatures.DiagramVisualization;
using DezignBaillies.Contracts.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseDiagramServiceTests
{
    private FeatureCatalog Catalog { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new() { Structure = new DatabaseStructure() };

    [Fact]
    public async Task FirstGeneratorAndFirstViewerOfItsFormatAreUsed()
    {
        var otherGenerator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "Second", "text");
        var generator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "First", "drawio");
        var wrongFormat = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "A viewer", "text");
        var otherViewer = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "C viewer", "drawio");
        var viewer = Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "B viewer", "drawio");

        // The extension of a format can differ from its name.
        Catalog.DiagramGenerators["First"].ContributionInfo.FileExtension = "xml";
        var diagram = await OpenAsync();

        Assert.Same(viewer.View, diagram.Viewer);
        Assert.Equal(("diagram", "drawio", "xml"), (diagram.Text, diagram.Format, diagram.FileExtension));

        Assert.Same(Repository.Structure, generator.ReceivedStructure);
        Assert.Equal("diagram", viewer.ReceivedDiagram);
        Assert.Null(otherGenerator.ReceivedStructure);
        Assert.Null(wrongFormat.ReceivedDiagram);
        Assert.Null(otherViewer.ReceivedDiagram);
    }

    [Fact]
    public async Task MissingGeneratorViewerOrStructureIsExplained()
    {
        await CheckErrorAsync("No diagram generator is available.");

        var generator = Add(Catalog.DiagramGenerators, new TestDiagramGeneration(), "Generator", "drawio");
        Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "Text viewer", "text");
        await CheckErrorAsync("No viewer is available for the format 'drawio'.");
        Assert.Null(generator.ReceivedStructure);

        Add(Catalog.DiagramViewers, new TestDiagramVisualization(), "Viewer", "drawio");
        Repository.Structure = null;
        await CheckErrorAsync("The database has not been analyzed.");
    }

    private async Task CheckErrorAsync(string message)
    {
        Assert.Equal(message, (await Assert.ThrowsAsync<InvalidOperationException>(OpenAsync)).Message);
    }

    private static T Add<T, TContract>(IDictionary<string, ICatalogEntry<TContract>> entries, T instance, string label, string format)
        where T : TContract
    {
        entries.Add(label, new CatalogEntry<TContract>
        {
            ModuleInfo = new TestModuleInfo(),
            ContributionInfo = new TestContributionInfo { Id = label, Label = label, Format = format },
            Instance = instance
        });
        return instance;
    }

    private Task<IDatabaseDiagram> OpenAsync()
    {
        var factory = new EntityFactory();
        var service = new DatabaseDiagramService(Repository, Catalog,
            new DiagramGenerationService(Catalog, new TestSettingsService()), new DiagramVisualizationService(Catalog));
        return service.OpenAsync(factory.CreateDatabase(1, "Sales", null, null, null, factory.CreateDatabaseStructure([])));
    }

    private class RepositoryStub : IDatabaseRepository
    {
        public IDatabaseStructure? Structure { get; set; }

        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => Task.FromResult(Structure);

        public Task<IList<IDatabase>> GetAllAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<bool> AddAsync(IDatabase database) => throw new NotSupportedException();
        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

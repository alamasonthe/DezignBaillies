using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Application.Databases;
using DezignBaillies.Application.ModuleFeatures.DiagramGeneration;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseDiagramServiceTests
{
    private FeatureCatalog Catalog { get; set; } = new();
    private StorageStub Storage { get; set; } = new();

    [Fact]
    public async Task DiagramOfTheSavedStructureIsWrittenByTheFirstGenerator()
    {
        var second = AddGenerator("b", "Second");
        var first = AddGenerator("a", "First");
        Storage.Structure = new DatabaseStructure();

        Assert.Equal("Sales.test", await GenerateAsync());

        Assert.Same(Storage.Structure, first.ReceivedStructure);
        Assert.Null(second.ReceivedStructure);
        Assert.Equal("diagram", Storage.SavedDiagram);
    }

    [Fact]
    public async Task MissingGeneratorOrStructureIsExplained()
    {
        Storage.Structure = new DatabaseStructure();
        Assert.Contains("generator", (await Assert.ThrowsAsync<InvalidOperationException>(GenerateAsync)).Message);

        AddGenerator("a", "First");
        Storage.Structure = null;
        Assert.Contains("not been analyzed", (await Assert.ThrowsAsync<InvalidOperationException>(GenerateAsync)).Message);
        Assert.Null(Storage.SavedDiagram);
    }

    private TestDiagramGeneration AddGenerator(string id, string label)
    {
        var generator = new TestDiagramGeneration();
        Catalog.DiagramGenerators.Add(id, new CatalogEntry<IDiagramGeneration>
        {
            ModuleInfo = new TestModuleInfo(),
            ContributionInfo = new TestContributionInfo { Id = id, Label = label },
            Instance = generator
        });
        return generator;
    }

    private Task<string> GenerateAsync()
    {
        var factory = new EntityFactory();
        var generation = new DiagramGenerationService(Catalog, new TestSettingsService());
        return new DatabaseDiagramService(Storage, Catalog, generation, Storage)
            .GenerateAsync(factory.CreateDatabase(1, "Sales", null, null, factory.CreateDatabaseStructure([])));
    }

    private class StorageStub : IDatabaseRepository, IDiagramStorage
    {
        public IDatabaseStructure? Structure { get; set; }
        public string? SavedDiagram { get; set; }

        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => Task.FromResult(Structure);

        public Task<string> SaveAsync(string name, string format, string diagram)
        {
            SavedDiagram = diagram;
            return Task.FromResult($"{name}.{format}");
        }

        public Task<IList<IDatabase>> GetAllAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<bool> AddAsync(IDatabase database) => throw new NotSupportedException();
        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

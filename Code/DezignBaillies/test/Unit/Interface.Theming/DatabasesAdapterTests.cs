using DezignBaillies.Adapters;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabasesAdapterTests
{
    [Fact]
    public async Task DatabasesAreSortedByNameAndShowTheirSourceAndTables()
    {
        var catalog = new FeatureCatalog();
        catalog.DatabaseAnalyses.Add("sqlite", new CatalogEntry<IDatabaseAnalysis>
        {
            ModuleInfo = null!,
            ContributionInfo = new ConnectionsAdapterTests.Metadata { Label = "SQLite" },
            Instance = null!
        });
        var databases = new DatabasesStub();
        databases.Add("warehouse", "missing.module");
        databases.Add("Sales", "sqlite");
        databases.Add("Empty", null);
        databases.TableCounts = new Dictionary<int, int> { [1] = 1, [2] = 0 };

        var items = await new DatabasesAdapter(databases, databases, catalog).GetDatabasesAsync();

        Assert.Equal(["Empty: No connection, Not analyzed", "Sales: SQLite, 0 tables", "warehouse: missing.module, 1 table"],
            items.Select(item => $"{item.Name}: {item.Source}, {item.Analysis}"));
    }

    internal class DatabasesStub : IApplicationStorage, IDatabaseService
    {
        public string? StorageError { get; set; }
        public IList<IDatabase> Databases { get; set; } = [];
        public IDictionary<int, int> TableCounts { get; set; } = new Dictionary<int, int>();

        public void Add(string name, string? contributionId)
        {
            var factory = new EntityFactory();
            var settings = contributionId is null ? null : factory.CreateConnectionSettings(contributionId, "{}");
            Databases.Add(factory.CreateDatabase(Databases.Count + 1, name, null, settings, factory.CreateDatabaseStructure([])));
        }

        public Task<string?> PrepareAsync() => Task.FromResult(StorageError);
        public Task<IList<IDatabase>> GetAllAsync() => Task.FromResult(Databases);
        public Task<IDatabaseNaming> GetNamingAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => Task.FromResult(TableCounts);
        public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings) =>
            throw new NotSupportedException();
    }
}

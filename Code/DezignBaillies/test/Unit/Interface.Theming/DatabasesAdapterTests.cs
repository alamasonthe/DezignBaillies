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
    public async Task DatabasesAreSortedByNameAndShowTheirSource()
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

        var items = await new DatabasesAdapter(databases, databases, catalog).GetDatabasesAsync();

        Assert.Equal(["Empty: No connection", "Sales: SQLite", "warehouse: missing.module"],
            items.Select(item => $"{item.Name}: {item.Source}"));
    }

    internal class DatabasesStub : IApplicationStorage, IDatabaseService
    {
        public string? StorageError { get; set; }
        public IList<IDatabase> Databases { get; set; } = [];

        public void Add(string name, string? contributionId)
        {
            var factory = new EntityFactory();
            var settings = contributionId is null ? null : factory.CreateConnectionSettings(contributionId, "{}");
            Databases.Add(factory.CreateDatabase(null, name, null, settings, factory.CreateDatabaseStructure([])));
        }

        public Task<string?> PrepareAsync() => Task.FromResult(StorageError);
        public Task<IList<IDatabase>> GetAllAsync() => Task.FromResult(Databases);
        public Task<IDatabaseNaming> GetNamingAsync() => throw new NotSupportedException();
        public Task<string?> AddAsync(string name, IConnectionSettings connectionSettings) => throw new NotSupportedException();
    }
}

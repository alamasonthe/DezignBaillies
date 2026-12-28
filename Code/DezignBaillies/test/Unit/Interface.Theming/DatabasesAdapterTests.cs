using System.Globalization;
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
    public async Task LastAnalyzedDatabaseIsFirstWithItsLocalDate()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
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
        databases.Add("Old", "sqlite", new DateTimeOffset(2026, 7, 1, 10, 42, 0, TimeSpan.Zero));
        databases.Add("New", "sqlite", new DateTimeOffset(2026, 12, 28, 23, 42, 0, TimeSpan.Zero));
        databases.Add("Failed", "sqlite");
        databases.TableCounts = new Dictionary<int, int> { [1] = 1, [2] = 0, [4] = 2, [5] = 3 };

        var items = await new DatabasesAdapter(databases, databases, catalog, new ParisTime()).GetDatabasesAsync();

        Assert.Equal(
            [
                "New: SQLite  ·  3 tables  ·  Analyzed 29/12/2026 00:42",
                "Old: SQLite  ·  2 tables  ·  Analyzed 01/07/2026 12:42",
                "Sales: SQLite  ·  0 tables",
                "warehouse: missing.module  ·  1 table",
                "Failed: SQLite  ·  Not analyzed",
                "Empty: No connection  ·  Not analyzed"
            ],
            items.Select(item => $"{item.Name}: {item.Details}"));
    }

    private class ParisTime : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    }

    internal class DatabasesStub : IApplicationStorage, IDatabaseService
    {
        public string? StorageError { get; set; }
        public IList<IDatabase> Databases { get; set; } = [];
        public IDictionary<int, int> TableCounts { get; set; } = new Dictionary<int, int>();

        public void Add(string name, string? contributionId, DateTimeOffset? lastAnalyzedAt = null)
        {
            var factory = new EntityFactory();
            var settings = contributionId is null ? null : factory.CreateConnectionSettings(contributionId, "{}");
            Databases.Add(factory.CreateDatabase(Databases.Count + 1, name, null, settings, lastAnalyzedAt, factory.CreateDatabaseStructure([])));
        }

        public Task<string?> PrepareAsync() => Task.FromResult(StorageError);
        public Task<IList<IDatabase>> GetAllAsync() => Task.FromResult(Databases);
        public Task<IDatabaseNaming> GetNamingAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => Task.FromResult(TableCounts);
        public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings) =>
            throw new NotSupportedException();
    }
}

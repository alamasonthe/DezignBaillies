using System.Globalization;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;
using DezignBaillies.Application;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseListViewModelTests
{
    [Fact]
    public async Task LastAnalyzedDatabaseIsFirstWithItsLocalDate()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var catalog = new FeatureCatalog();
        catalog.DatabaseAnalyses.Add("sqlite", new CatalogEntry<IDatabaseAnalysis>
        {
            ModuleInfo = null!,
            ContributionInfo = new ConnectionsServiceTests.Metadata { Label = "SQLite" },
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

        using var analysis = new AnalysisService(new AnalysisServiceTests.StructuresStub { Analysis = () => throw new NotSupportedException() }, new StatusService());
        var list = new DatabaseListViewModel(databases, new DisplaySettingsViewModelTests.RepositoryStub().CreateService(), catalog, new ParisTime(), analysis);
        var items = (await list.LoadAsync()).Databases;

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

        // The last opening counts more than the last analysis.
        databases.Databases[1].LastOpenedAt = new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);
        databases.Databases[3].LastOpenedAt = new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
        items = (await list.LoadAsync()).Databases;
        Assert.Equal(["Sales", "New", "Old", "warehouse", "Failed", "Empty"], items.Select(item => item.Name));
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
        public Task<IDatabaseNaming> GetNamingAsync(IDatabase? edited = null) => throw new NotSupportedException();
        public Task<string?> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings) => throw new NotSupportedException();
        public Task RemoveAsync(IDatabase database) => throw new NotSupportedException();
        public Task SaveOpeningAsync(IDatabase database)
        {
            database.LastOpenedAt = DateTimeOffset.UtcNow;
            return Task.CompletedTask;
        }
        public Task<IDictionary<int, int>> GetTableCountsAsync() => Task.FromResult(TableCounts);
        public Task<(IDatabase? Database, string? ErrorMessage)> AddAsync(string name, IConnectionSettings connectionSettings) =>
            throw new NotSupportedException();
    }
}

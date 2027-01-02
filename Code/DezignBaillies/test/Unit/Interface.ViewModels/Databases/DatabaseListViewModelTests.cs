using System.Globalization;
using DezignBaillies.Application.Catalog;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Services;
using DezignBaillies.ViewModels.Databases;
using TestSupport;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseListViewModelTests
{
    [Fact]
    public async Task LastAnalyzedDatabaseIsFirstWithItsLocalDate()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var catalog = new ContributionCatalog();
        catalog.DatabaseAnalyses.Add("sqlite", new ContributionCatalogEntry<IDatabaseAnalysis>
        {
            Module = null!,
            Contribution = new ContributionStub { Label = "SQLite" },
            Instance = null!
        });
        var databases = new DatabaseServiceStub();
        databases.Add("warehouse", "missing.module");
        databases.Add("Sales", "sqlite");
        databases.Add("Empty", null);
        databases.Add("Old", "sqlite", new DateTimeOffset(2026, 7, 1, 10, 42, 0, TimeSpan.Zero));
        databases.Add("New", "sqlite", new DateTimeOffset(2026, 12, 28, 23, 42, 0, TimeSpan.Zero));
        databases.Add("Failed", "sqlite");
        var structures = new DatabaseStructureServiceStub { TableCounts = new Dictionary<int, int> { [1] = 1, [2] = 0, [4] = 2, [5] = 3 } };

        using var analysis = new AnalysisService(structures, new StatusService());
        var list = new DatabaseListViewModel(databases, structures, new DisplayModelRepositoryStub().CreateService(), catalog, new ParisTime(), analysis, new LoggerStub());
        var items = (await list.LoadAsync()).Databases;

        Assert.Equal(
            [
                "New: SQLite  ·  3 tables  ·  Structure read 29/12/2026 00:42",
                "Old: SQLite  ·  2 tables  ·  Structure read 01/07/2026 12:42",
                "Sales: SQLite  ·  0 tables",
                "warehouse: missing.module  ·  1 table",
                "Failed: SQLite  ·  Structure not read",
                "Empty: No connection  ·  Structure not read"
            ],
            items.Select(item => $"{item.Name}: {item.Details}"));

        // The last opening counts more than the last analysis.
        databases.Databases[1].LastOpenedAt = new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);
        databases.Databases[3].LastOpenedAt = new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
        items = (await list.LoadAsync()).Databases;
        Assert.Equal(["Sales", "New", "Old", "warehouse", "Failed", "Empty"], items.Select(item => item.Name));
    }

    [Fact]
    public async Task FailureIsShownWithoutTechnicalTextAndLoggedWithIt()
    {
        var structures = new DatabaseStructureServiceStub();
        var logger = new LoggerStub();
        using var analysis = new AnalysisService(structures, new StatusService());

        // Without service, the reading fails with a technical error.
        var list = new DatabaseListViewModel(null!, structures, new DisplayModelRepositoryStub().CreateService(), new ContributionCatalog(), TimeProvider.System, analysis, logger);
        var (databases, error) = await list.LoadAsync();

        Assert.Empty(databases);
        Assert.Equal("The saved databases could not be read. The details are in the log file of the application.", error);
        Assert.Contains(nameof(NullReferenceException), Assert.Single(logger.Lines));
    }

    private class ParisTime : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
    }
}

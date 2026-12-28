using DezignBaillies.Application;
using DezignBaillies.Application.Databases;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseExplorationServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new();
    private TestSettingsService Settings { get; set; } = new();
    private IDictionary<string, ITable> Tables { get; set; } = new Dictionary<string, ITable>();

    // Invoice references Customer. InvoiceLine references Invoice and Product. Customer references Country.
    // Employee references itself. Left and Right reference each other. Log has no link.
    private IDatabaseStructure Structure { get; set; }

    public DatabaseExplorationServiceTests()
    {
        foreach (var name in new[] { "InvoiceLine", "Invoice", "Customer", "Country", "Product", "Employee", "Left", "Right", "Log" })
            Tables.Add(name, Factory.CreateTable("dbo", name, [Factory.CreateColumn("Id", "int", false)], null, []));
        foreach (var (source, target) in new[] { ("InvoiceLine", "Invoice"), ("InvoiceLine", "Product"), ("Invoice", "Customer"),
            ("Customer", "Country"), ("Employee", "Employee"), ("Left", "Right"), ("Right", "Left") })
        {
            Tables[source].ForeignKeys.Add(Factory.CreateForeignKey($"{source}-{target}", Tables[target],
                [(Tables[source].Columns[0], Tables[target].Columns[0])]));
        }

        Structure = Factory.CreateDatabaseStructure([
            Factory.CreateSchema(1, "dbo", [.. Tables.Values], [Factory.CreateView("dbo", "Totals", [], null)], []),
            Factory.CreateSchema(2, "empty", [], [], [])]);
    }

    [Theory]
    [InlineData(1, "InvoiceLine Invoice Customer", "InvoiceLine-Invoice Invoice-Customer")]
    [InlineData(2, "InvoiceLine Invoice Customer Country Product", "InvoiceLine-Invoice InvoiceLine-Product Invoice-Customer Customer-Country")]
    [InlineData(5, "InvoiceLine Invoice Customer Country Product", "InvoiceLine-Invoice InvoiceLine-Product Invoice-Customer Customer-Country")]
    public void NeighborsAreFoundInBothDirectionsUpToTheLevel(int levels, string tables, string keys) =>
        Check("Invoice", levels, tables, keys);

    [Theory]
    [InlineData("Employee", "Employee", "Employee-Employee")]
    [InlineData("Left", "Left Right", "Left-Right Right-Left")]
    [InlineData("Log", "Log", "")]
    public void CyclesAndIsolatedTablesAreSupported(string start, string tables, string keys) =>
        Check(start, 3, tables, keys);

    [Theory]
    [InlineData(null, 2)]
    [InlineData("", 2)]
    [InlineData("many", 2)]
    [InlineData("0", 2)]
    [InlineData("-1", 2)]
    [InlineData("6", 2)]
    [InlineData("1", 1)]
    [InlineData("5", 5)]
    public async Task MissingOrInvalidSettingGivesTwoLevels(string? setting, int levels)
    {
        if (setting is not null)
            Settings.Values["NeighborLevels"] = setting;
        Assert.Equal(levels, await CreateService().GetDefaultLevelsAsync());
    }

    [Theory]
    [InlineData(null, 50, false)]
    [InlineData(null, 51, true)]
    [InlineData("many", 50, false)]
    [InlineData("-1", 51, true)]
    [InlineData("3", 3, false)]
    [InlineData("3", 4, true)]
    [InlineData("0", 1, true)]
    public async Task DatabaseIsLargeAboveTheLimitOfTheSettings(string? setting, int tableCount, bool expected)
    {
        if (setting is not null)
            Settings.Values["FullDiagramTableLimit"] = setting;

        // The tables of every schema are counted.
        var tables = Enumerable.Range(1, tableCount).Select(index => Factory.CreateTable("dbo", $"Table{index}", [], null, [])).ToList();
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", tables.Take(1).ToList(), [], []),
            Factory.CreateSchema(null, "sales", tables.Skip(1).ToList(), [], [])]);
        Assert.Equal(expected, await CreateService().IsLargeAsync(structure));
    }

    [Fact]
    public void OriginalStructureIsNotChanged()
    {
        CreateService().GetNeighborhood(Structure, Tables["Customer"], 1);
        Assert.Equal(["Invoice", "Product"], Tables["InvoiceLine"].ForeignKeys.Select(key => key.ReferencedTable.Name));
        Assert.Same(Tables["Customer"], Assert.Single(Tables["Invoice"].ForeignKeys).ReferencedTable);
    }

    [Fact]
    public async Task SavedStructureIsReadAndItsAbsenceIsExplained()
    {
        var database = Factory.CreateDatabase(1, "Sales", null, null, null, Factory.CreateDatabaseStructure([]));
        Repository.Structure = Structure;
        Assert.Same(Structure, await CreateService().LoadStructureAsync(database));

        Repository.Structure = null;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().LoadStructureAsync(database));
        Assert.Equal("The database has not been analyzed.", error.Message);
    }

    private void Check(string start, int levels, string tables, string keys)
    {
        var result = CreateService().GetNeighborhood(Structure, Tables[start], levels);
        var schema = Assert.Single(result.Schemas);
        Assert.Equal((1, "dbo", 0), (schema.Id, schema.Name, schema.Views.Count));
        Assert.Equal(tables, string.Join(' ', schema.Tables.Select(table => table.Name)));

        var links = schema.Tables.SelectMany(table => table.ForeignKeys).ToList();
        Assert.Equal(keys, string.Join(' ', links.Select(key => key.Name)));

        // A generator finds the box of a referenced table with this object.
        Assert.All(links, key => Assert.Contains(key.ReferencedTable, schema.Tables));
        Assert.All(schema.Tables, table => Assert.Same(Tables[table.Name].Columns[0], Assert.Single(table.Columns)));
    }

    private DatabaseExplorationService CreateService() => new(Repository, Factory, Settings);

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

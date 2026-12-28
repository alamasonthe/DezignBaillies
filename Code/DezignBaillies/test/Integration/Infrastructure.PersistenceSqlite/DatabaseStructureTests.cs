using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersistenceSqlite.EF;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public sealed class DatabaseStructureTests : IDisposable
{
    private string Folder { get; set; } = Path.Combine(Path.GetTempPath(), $"DezignBaillies_{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(Folder, "application.db");
    private ServiceProvider Services { get; set; }
    private IDatabaseRepository Repository => Services.GetRequiredService<IDatabaseRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public DatabaseStructureTests()
    {
        Directory.CreateDirectory(Folder);
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsService>(new TestSettings { DatabasePath = DatabasePath });
        services.AddSingleton<ILogger, TestLogger>();
        Services = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        Services.Dispose();
        Directory.Delete(Folder, true);
    }

    [Fact]
    public async Task CompleteStructureIsReadAsItWasSaved()
    {
        var database = await AddDatabaseAsync("Sales");
        var structure = CreateStructure();
        await SaveAsync(database, structure);

        var saved = await Repository.GetStructureAsync(database.Id!.Value);

        Assert.NotNull(saved);
        Assert.Equal(Describe(structure), Describe(saved));

        // The links must lead to the objects of the structure, not to copies.
        var tables = saved.Schemas.SelectMany(schema => schema.Tables).ToList();
        foreach (var table in tables)
        {
            Assert.All(table.PrimaryKey?.Columns ?? [], column => Assert.Contains(column, table.Columns));
            foreach (var foreignKey in table.ForeignKeys)
            {
                Assert.Contains(foreignKey.ReferencedTable, tables);
                Assert.All(foreignKey.ColumnPairs, pair => Assert.Contains(pair.SourceColumn, table.Columns));
                Assert.All(foreignKey.ColumnPairs, pair => Assert.Contains(pair.ReferencedColumn, foreignKey.ReferencedTable.Columns));
            }
        }
    }

    [Fact]
    public async Task DatabaseWithoutTablesDiffersFromADatabaseNeverAnalyzed()
    {
        var empty = await AddDatabaseAsync("Empty");
        var full = await AddDatabaseAsync("Full");
        var neverAnalyzed = await AddDatabaseAsync("Never analyzed");
        await SaveAsync(empty, Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "main", [])]));
        await SaveAsync(full, CreateStructure());

        var counts = await Repository.GetTableCountsAsync();

        Assert.Equal(2, counts.Count);
        Assert.Equal(0, counts[empty.Id!.Value]);
        Assert.Equal(4, counts[full.Id!.Value]);
        Assert.Null(await Repository.GetStructureAsync(neverAnalyzed.Id!.Value));
    }

    [Fact]
    public async Task RefusedStructureLeavesNothingInTheDatabase()
    {
        var database = await AddDatabaseAsync("Sales");
        var structure = CreateStructure();
        structure.Schemas[1].Tables[0].Columns.Add(Factory.CreateColumn("Id", "TEXT", true));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(database, structure));

        CheckNothingIsSaved();
        Assert.Empty(await Repository.GetTableCountsAsync());
    }

    [Fact]
    public async Task CancelledSaveLeavesNothingInTheDatabase()
    {
        var database = await AddDatabaseAsync("Sales");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Repository.SaveStructureAsync(database, CreateStructure(), new CancellationToken(true)));

        CheckNothingIsSaved();
        Assert.Single(await Repository.GetAllAsync());
    }

    [Fact]
    public async Task DeletingADatabaseDeletesOnlyItsStructure()
    {
        var first = await AddDatabaseAsync("First");
        var second = await AddDatabaseAsync("Second");
        await SaveAsync(first, CreateStructure());
        await SaveAsync(second, CreateStructure());

        Read($"DELETE FROM Databases WHERE Id = {first.Id}");

        Assert.Equal(4L, Read("SELECT COUNT(*) FROM Tables"));
        Assert.Equal(Describe(CreateStructure()), Describe((await Repository.GetStructureAsync(second.Id!.Value))!));
        Assert.Null(Read("SELECT * FROM pragma_foreign_key_check"));
    }

    [Fact]
    public async Task DatabaseOfTheFirstVersionIsCopiedThenUpdatedWithItsContent()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261227204954_InitialCreate", TestContext.Current.CancellationToken);
        }
        Read("INSERT INTO Databases (Name, ContributionId, ConnectionSettingsJson) VALUES ('Sales', 'sqlite', '{}')");
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE name = 'Tables'"));

        await PrepareAsync();

        var database = Assert.Single(await Repository.GetAllAsync());
        Assert.Equal("Sales", database.Name);
        Assert.Equal("{}", database.ConnectionSettings?.ConnectionSettingsJson);
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
        Assert.Equal(DBNull.Value, Read("SELECT ConnectionSettingsJson FROM Databases"));
        Assert.DoesNotContain("{}", (string)Read("SELECT ProtectedConnectionSettings FROM Databases")!);
        Assert.Empty(await Repository.GetTableCountsAsync());
        await SaveAsync(database, CreateStructure());
        Assert.Equal(4, (await Repository.GetTableCountsAsync())[database.Id!.Value]);
    }

    // Composite keys in another order than the columns, a self reference, a cycle and a link between schemas.
    private IDatabaseStructure CreateStructure()
    {
        var customerId = Factory.CreateColumn("Id", "INTEGER", false);
        var favorite = Factory.CreateColumn("FavoriteOrder", "INTEGER", true);
        var customers = Factory.CreateTable("main", "Customers", [favorite, customerId], Factory.CreatePrimaryKey("PK_Customers", [customerId]), []);

        var number = Factory.CreateColumn("Number", "INTEGER", false);
        var year = Factory.CreateColumn("Year", "SMALLINT", false);
        var parentNumber = Factory.CreateColumn("ParentNumber", "INTEGER", true);
        var parentYear = Factory.CreateColumn("ParentYear", "SMALLINT", true);
        var customer = Factory.CreateColumn("Customer", "INTEGER", false);
        var orders = Factory.CreateTable("main", "Orders", [number, year, parentNumber, parentYear, customer],
            Factory.CreatePrimaryKey(null, [year, number]), []);

        var archived = Factory.CreateColumn("Id", "INTEGER", false);
        var archives = Factory.CreateTable("archive", "Customers", [archived], null, []);
        var notes = Factory.CreateTable("archive", "Agenda", [], null, []);

        orders.ForeignKeys.Add(Factory.CreateForeignKey("FK_Z_Parent", orders, [(parentYear, year), (parentNumber, number)]));
        orders.ForeignKeys.Add(Factory.CreateForeignKey("FK_A_Customer", customers, [(customer, customerId)]));
        customers.ForeignKeys.Add(Factory.CreateForeignKey("FK_Favorite", orders, [(favorite, number)]));
        archives.ForeignKeys.Add(Factory.CreateForeignKey("FK_Origin", customers, [(archived, customerId)]));

        return Factory.CreateDatabaseStructure(
            [Factory.CreateSchema(null, "main", [orders, customers]), Factory.CreateSchema(null, "archive", [archives, notes])]);
    }

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        from schema in structure.Schemas
        from table in schema.Tables
        select $"{schema.Name}/{table.SchemaName}.{table.Name}"
            + $" [{string.Join(", ", table.Columns.Select(column => $"{column.Name} {column.DataType} {column.IsNullable}"))}]"
            + $" {table.PrimaryKey?.Name}({string.Join(", ", table.PrimaryKey?.Columns.Select(column => column.Name) ?? [])})"
            + string.Concat(table.ForeignKeys.Select(key => $" {key.Name}->{key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $"({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.SourceColumn.Name}={pair.ReferencedColumn.Name}"))})")));

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        await PrepareAsync();
        var database = Factory.CreateDatabase(null, name, null, null, Factory.CreateDatabaseStructure([]));
        Assert.True(await Repository.AddAsync(database));
        return database;
    }

    private async Task PrepareAsync() =>
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());

    private Task SaveAsync(IDatabase database, IDatabaseStructure structure) =>
        Repository.SaveStructureAsync(database, structure, TestContext.Current.CancellationToken);

    private void CheckNothingIsSaved()
    {
        foreach (var table in new[] { "Schemas", "Tables", "Columns", "ForeignKeys", "ForeignKeyColumns" })
            Assert.Equal(0L, Read($"SELECT COUNT(*) FROM {table}"));
    }

    private object? Read(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False;Foreign Keys=True");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}

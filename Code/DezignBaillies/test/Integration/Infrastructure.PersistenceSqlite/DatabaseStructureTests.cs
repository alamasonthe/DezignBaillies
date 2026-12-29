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
    private DateTimeOffset AnalyzedAt { get; set; } = new(2026, 12, 28, 10, 42, 7, 123, TimeSpan.Zero);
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
        var views = saved.Schemas.SelectMany(schema => schema.Views).ToList();
        Assert.All(views[0].Dependencies!.Tables, table => Assert.Contains(table, tables));
        Assert.Same(views[2], Assert.Single(views[0].Dependencies!.Views));
        var procedures = saved.Schemas.SelectMany(schema => schema.StoredProcedures).ToList();
        Assert.Equal([procedures[0], procedures[2]], procedures[2].Dependencies!.StoredProcedures);
        Assert.Same(views[0], Assert.Single(procedures[2].Dependencies!.Views));
        var functions = saved.Schemas.SelectMany(schema => schema.Functions).ToList();
        Assert.Equal([functions[0], functions[2]], functions[2].Dependencies!.Functions);
        Assert.Same(functions[0], Assert.Single(procedures[2].Dependencies!.Functions));
        Assert.Same(functions[2], Assert.Single(views[0].Dependencies!.Functions));
    }

    [Fact]
    public async Task NewStructureReplacesThePreviousOne()
    {
        var database = await AddDatabaseAsync("Sales");
        await SaveAsync(database, CreateStructure());
        var structure = CreateStructure();
        structure.Schemas[0].Views.RemoveAt(0);
        structure.Schemas[1].Views.RemoveAt(0);
        structure.Schemas[1].StoredProcedures[0].Dependencies!.Views.Clear();
        structure.Schemas[1].Functions[0].Dependencies!.Views.Clear();
        structure.Schemas[1].StoredProcedures[0].Name = "Renamed";

        await SaveAsync(database, structure, AnalyzedAt.AddDays(1));

        Assert.Equal(AnalyzedAt.AddDays(1), Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);
        Assert.Equal(Describe(structure), Describe((await Repository.GetStructureAsync(database.Id!.Value))!));
        Assert.Equal(1L, Read("SELECT COUNT(*) FROM Views"));
        Assert.Equal(3L, Read("SELECT COUNT(*) FROM StoredProcedures"));
        Assert.Equal(5L, Read("SELECT COUNT(*) FROM StoredProcedureDependencies"));
        Assert.Equal(3L, Read("SELECT COUNT(*) FROM Functions"));
    }

    [Fact]
    public async Task DateOfTheAnalysisIsReadInUniversalTime()
    {
        var database = await AddDatabaseAsync("Sales");
        Assert.Null(Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);

        await SaveAsync(database, CreateStructure());

        var saved = Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt;
        Assert.Equal(AnalyzedAt, saved);
        Assert.Equal(TimeSpan.Zero, saved!.Value.Offset);
    }

    [Fact]
    public async Task DatabaseWithoutTablesDiffersFromADatabaseNeverAnalyzed()
    {
        var empty = await AddDatabaseAsync("Empty");
        var full = await AddDatabaseAsync("Full");
        var neverAnalyzed = await AddDatabaseAsync("Never analyzed");
        await SaveAsync(empty, Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "main", [], [], [], [])]));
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
        Assert.Null(Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);
        Assert.Empty(await Repository.GetTableCountsAsync());
    }

    [Fact]
    public async Task CancelledSaveLeavesNothingInTheDatabase()
    {
        var database = await AddDatabaseAsync("Sales");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Repository.SaveStructureAsync(database, CreateStructure(), AnalyzedAt, new CancellationToken(true)));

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

    [Fact]
    public async Task StructureOfThePreviousVersionIsKeptWithoutViews()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261228004234_ProtectConnectionSettings", TestContext.Current.CancellationToken);
        }
        Read("""
            INSERT INTO Databases (Id, Name, IsAnalyzed) VALUES (1, 'Sales', 1);
            INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES (1, 1, 0, 'main');
            INSERT INTO Tables (SchemaId, Position, Name) VALUES (1, 0, 'Orders');
            """);

        await PrepareAsync();

        var schema = Assert.Single((await Repository.GetStructureAsync(1))!.Schemas);
        Assert.Equal("Orders", Assert.Single(schema.Tables).Name);
        Assert.Empty(schema.Views);
        Assert.Empty(schema.StoredProcedures);
        Assert.Empty(schema.Functions);
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
    }

    [Fact]
    public async Task DatabaseAnalyzedBeforeTheDateWasSavedStaysAnalyzed()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261228084933_AddViewsAndStoredProcedures", TestContext.Current.CancellationToken);
        }
        Read("INSERT INTO Databases (Id, Name, IsAnalyzed) VALUES (1, 'Sales', 1)");

        await PrepareAsync();

        Assert.Null(Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);
        Assert.Equal(0, (await Repository.GetTableCountsAsync())[1]);
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
    }

    [Fact]
    public async Task ViewsAndProceduresOfThePreviousVersionsHaveUnknownTables()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261228175230_AddPerspectives", TestContext.Current.CancellationToken);
        }
        Read("""
            INSERT INTO Databases (Id, Name, IsAnalyzed) VALUES (1, 'Sales', 1);
            INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES (1, 1, 0, 'main');
            INSERT INTO Views (SchemaId, Position, Name) VALUES (1, 0, 'Totals');
            INSERT INTO StoredProcedures (SchemaId, Position, Name) VALUES (1, 0, 'Refresh');
            """);

        await PrepareAsync();

        var schema = Assert.Single((await Repository.GetStructureAsync(1))!.Schemas);
        var objects = new IDependentObject[] { Assert.Single(schema.Views), Assert.Single(schema.StoredProcedures) };
        Assert.Equal(["Totals", "Refresh"], objects.Select(item => item.Name));
        Assert.All(objects, item => Assert.Equal((null, null), (item.Dependencies, item.DependenciesError)));
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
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

        var names = Factory.CreateView("main", "Names",
            [Factory.CreateColumn("Label", "TEXT", true), Factory.CreateColumn("Code", "INTEGER", false)], "CREATE VIEW Names\r\nAS 'été'");
        var broken = Factory.CreateView("main", "Broken", [], null);
        broken.DependenciesError = "no such table";
        var both = Factory.CreateView("archive", "Both", [], null);
        // Two functions that use each other, and one of them uses itself.
        var getTotal = Factory.CreateFunction("archive", "GetTotal", "CREATE FUNCTION");
        var twice = Factory.CreateFunction("main", "Twice", null);
        var native = Factory.CreateFunction("main", "Native", null);
        native.DependenciesError = "no text";
        getTotal.Dependencies = Factory.CreateDependencies([orders], [both], [], [twice, getTotal]);
        twice.Dependencies = Factory.CreateDependencies([], [], [], [getTotal]);
        names.Dependencies = Factory.CreateDependencies([customers, archives], [both], [], [getTotal]);
        both.Dependencies = Factory.CreateDependencies([], [], [], []);
        var refresh = Factory.CreateStoredProcedure("archive", "Refresh",
            [
                Factory.CreateProcedureParameter("@Year", "smallint", ParameterDirectionEnum.Input),
                Factory.CreateProcedureParameter("@Count", "int", ParameterDirectionEnum.InputOutput),
                Factory.CreateProcedureParameter("@Code", "int", ParameterDirectionEnum.Output)
            ], "CREATE PROCEDURE");
        var start = Factory.CreateStoredProcedure("main", "Start", [], null);
        var compiled = Factory.CreateStoredProcedure("main", "Compiled", [], null);
        compiled.DependenciesError = "no text";

        // Two procedures that call each other, and one of them calls itself.
        refresh.Dependencies = Factory.CreateDependencies([orders], [names], [start, refresh], [twice]);
        start.Dependencies = Factory.CreateDependencies([], [], [refresh], []);

        // Some columns, no column, a list that is not complete and a list never read.
        names.Dependencies.UsedColumns.Add(customers, [customers.Columns[0]]);
        names.Dependencies.UsedColumns.Add(archives, []);
        refresh.Dependencies.UsedColumns.Add(orders, null);

        return Factory.CreateDatabaseStructure(
            [Factory.CreateSchema(null, "main", [orders, customers], [names, broken], [start, compiled], [twice, native]), Factory.CreateSchema(null, "archive", [archives, notes], [both], [refresh], [getTotal])]);
    }

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            DescribeTables(structure),
            .. structure.Schemas.SelectMany(schema => schema.Views, (schema, view) => $"{schema.Name}/{view.SchemaName}.{view.Name} {view.Definition}"
                + string.Concat(view.Columns.Select(column => $" {column.Name} {column.DataType} {column.IsNullable}"))
                + DescribeDependencies(view)),
            .. structure.Schemas.SelectMany(schema => schema.StoredProcedures, (schema, procedure) =>
                $"{schema.Name}/{procedure.SchemaName}.{procedure.Name} {procedure.Definition}"
                + string.Concat(procedure.Parameters.Select(parameter => $" {parameter.Name} {parameter.DataType} {parameter.Direction}"))
                + DescribeDependencies(procedure)),
            .. structure.Schemas.SelectMany(schema => schema.Functions, (schema, function) =>
                $"{schema.Name}/{function.SchemaName}.{function.Name} {function.Definition}{DescribeDependencies(function)}")
        ]);

    private static string DescribeDependencies(IDependentObject source) => source.Dependencies is not { } dependencies
        ? $" unknown {source.DependenciesError}"
        : string.Concat(dependencies.Tables.Select(table => $" {table.SchemaName}.{table.Name}"
            + (dependencies.UsedColumns.TryGetValue(table, out var columns) ? $"({(columns is null ? "?" : string.Join(", ", columns.Select(column => column.Name)))})" : "")))
            + string.Concat(dependencies.Views.Select(used => $" view {used.SchemaName}.{used.Name}"))
            + string.Concat(dependencies.StoredProcedures.Select(used => $" procedure {used.SchemaName}.{used.Name}"))
            + string.Concat(dependencies.Functions.Select(used => $" function {used.SchemaName}.{used.Name}"));

    private static string DescribeTables(IDatabaseStructure structure) => string.Join("\n",
        from schema in structure.Schemas
        from table in schema.Tables
        select $"{schema.Name}/{table.SchemaName}.{table.Name}"
            + $" [{string.Join(", ", table.Columns.Select(column => $"{column.Name} {column.DataType} {column.IsNullable}"))}]"
            + $" {table.PrimaryKey?.Name}({string.Join(", ", table.PrimaryKey?.Columns.Select(column => column.Name) ?? [])})"
            + string.Concat(table.ForeignKeys.Select(key => $" {key.Name}->{key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $"({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.SourceColumn.Name}={pair.ReferencedColumn.Name}"))})")));

    [Fact]
    public async Task EditedDatabaseKeepsItsAnalysisAndRemovedOneLeavesNothing()
    {
        var database = await AddDatabaseAsync("Sales");
        var other = await AddDatabaseAsync("Stock");
        await SaveAsync(database, CreateStructure());
        await SaveAsync(other, CreateStructure());
        var perspectives = Services.GetRequiredService<IPerspectiveRepository>();
        var favorites = Services.GetRequiredService<IFavoriteRepository>();
        foreach (var item in new[] { database, other })
        {
            var perspective = Factory.CreatePerspective(null, "Billing", [("dbo", "Orders")]);
            perspective.FavoriteColumns.Add(("dbo", "Orders", "Date"));
            await perspectives.AddAsync(item, perspective);
            await favorites.AddAsync(item, ("dbo", "Orders", "Date"));
        }

        var settings = Factory.CreateConnectionSettings("sqlite", "{\"Password\":\"NewSecret\"}");
        Assert.False(await Repository.UpdateAsync(database, "STOCK", settings));
        Assert.True(await Repository.UpdateAsync(database, "Sales 2", settings));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.UpdateAsync(database, "Sales 3", settings));

        var edited = (await Repository.GetAllAsync()).Single(item => item.Id == database.Id);
        Assert.Equal(("Sales 2", settings.ConnectionSettingsJson, AnalyzedAt), (edited.Name, edited.ConnectionSettings?.ConnectionSettingsJson, edited.LastAnalyzedAt));
        Assert.DoesNotContain("NewSecret", (string)Read("SELECT ProtectedConnectionSettings FROM Databases WHERE Name = 'Sales 2'")!);
        Assert.Equal(Describe(CreateStructure()), Describe((await Repository.GetStructureAsync(edited.Id!.Value))!));
        Assert.Single(await perspectives.GetAllAsync(edited));
        Assert.Single(await favorites.GetAllAsync(edited));

        await Repository.SaveOpeningAsync(edited, AnalyzedAt.AddHours(1));
        Assert.Equal(AnalyzedAt.AddHours(1), (await Repository.GetAllAsync()).Single(item => item.Id == edited.Id).LastOpenedAt);

        await Repository.DeleteAsync(edited);
        Assert.Equal("Stock", Assert.Single(await Repository.GetAllAsync()).Name);
        Assert.Equal(Describe(CreateStructure()), Describe((await Repository.GetStructureAsync(other.Id!.Value))!));
        foreach (var table in new[] { "Perspectives", "PerspectiveTables", "PerspectiveFavoriteColumns", "FavoriteColumns" })
            Assert.Equal(1L, Read($"SELECT COUNT(*) FROM {table}"));
        Assert.Null(Read("SELECT * FROM pragma_foreign_key_check"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.DeleteAsync(edited));
    }

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        await PrepareAsync();
        var database = Factory.CreateDatabase(null, name, null, null, null, Factory.CreateDatabaseStructure([]));
        Assert.True(await Repository.AddAsync(database));
        return database;
    }

    private async Task PrepareAsync() =>
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());

    private Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset? analyzedAt = null) =>
        Repository.SaveStructureAsync(database, structure, analyzedAt ?? AnalyzedAt, TestContext.Current.CancellationToken);

    private void CheckNothingIsSaved()
    {
        foreach (var table in new[] { "Schemas", "Tables", "Columns", "ForeignKeys", "ForeignKeyColumns", "Views", "ViewColumns", "ViewDependencies", "StoredProcedures", "ProcedureParameters", "StoredProcedureDependencies", "Functions", "FunctionDependencies" })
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

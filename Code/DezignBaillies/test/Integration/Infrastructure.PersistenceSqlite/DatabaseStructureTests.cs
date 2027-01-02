using Bootstrap;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.CrossCutting;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Modules;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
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
    private IDatabaseStructureRepository Structures => Services.GetRequiredService<IDatabaseStructureRepository>();
    private IEntityFactory Factory => Services.GetRequiredService<IEntityFactory>();

    public DatabaseStructureTests()
    {
        Directory.CreateDirectory(Folder);
        var services = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf);
        services.AddSingleton<ISettingsRepository>(new TestSettings { DatabasePath = DatabasePath });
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

        var saved = await Structures.GetAsync(database.Id!.Value);

        Assert.NotNull(saved);
        Assert.Equal(Describe(structure), Describe(saved));

        // The links must lead to the objects of the structure, not to copies.
        var tables = saved.Tables.ToList();
        foreach (var table in tables)
        {
            Assert.All(table.PrimaryKey?.Columns ?? [], column => Assert.Contains(column, table.Columns));
            foreach (var foreignKey in table.ForeignKeys)
            {
                Assert.Contains(foreignKey.ReferencedTable, tables);
                Assert.All(foreignKey.ColumnPairs, pair => Assert.Contains(pair.ReferencingColumn, table.Columns));
                Assert.All(foreignKey.ColumnPairs, pair => Assert.Contains(pair.ReferencedColumn, foreignKey.ReferencedTable.Columns));
            }
        }
        var views = saved.Views.ToList();
        Assert.All(views[0].Dependencies!.Tables, table => Assert.Contains(table, tables));
        Assert.Same(views[2], Assert.Single(views[0].Dependencies!.Views));
        var procedures = saved.Procedures.ToList();
        Assert.Equal([procedures[0], procedures[2]], procedures[2].Dependencies!.Procedures);
        Assert.Same(views[0], Assert.Single(procedures[2].Dependencies!.Views));
        var functions = saved.Functions.ToList();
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
        structure.Views.RemoveAt(0);
        structure.Views.RemoveAt(1);
        structure.Procedures[2].Dependencies!.Views.Clear();
        structure.Functions[2].Dependencies!.Views.Clear();
        structure.Procedures[2].Name = "Renamed";
        structure.SpecificDatabaseObjects.RemoveAt(2);

        await SaveAsync(database, structure, AnalyzedAt.AddDays(1));

        Assert.Equal(AnalyzedAt.AddDays(1), Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);
        Assert.Equal(Describe(structure), Describe((await Structures.GetAsync(database.Id!.Value))!));
        Assert.Equal(1L, Read("SELECT COUNT(*) FROM Views"));
        Assert.Equal(3L, Read("SELECT COUNT(*) FROM StoredProcedures"));
        Assert.Equal(5L, Read("SELECT COUNT(*) FROM StoredProcedureDependencies"));
        Assert.Equal(3L, Read("SELECT COUNT(*) FROM Functions"));
        Assert.Equal(2L, Read("SELECT COUNT(*) FROM SpecificDatabaseObjects"));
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
        await SaveAsync(empty, Factory.CreateDatabaseStructure([], [], [], []));
        await SaveAsync(full, CreateStructure());

        var counts = await Structures.GetTableCountsAsync();

        Assert.Equal(2, counts.Count);
        Assert.Equal(0, counts[empty.Id!.Value]);
        Assert.Equal(4, counts[full.Id!.Value]);
        Assert.Null(await Structures.GetAsync(neverAnalyzed.Id!.Value));
    }

    [Fact]
    public async Task RefusedStructureLeavesNothingInTheDatabase()
    {
        var database = await AddDatabaseAsync("Sales");
        var structure = CreateStructure();
        structure.Tables[2].Columns.Add(Factory.CreateColumn("Id", "TEXT", true));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(database, structure));

        CheckNothingIsSaved();
        Assert.Null(Assert.Single(await Repository.GetAllAsync()).LastAnalyzedAt);
        Assert.Empty(await Structures.GetTableCountsAsync());
    }

    [Fact]
    public async Task CancelledSaveLeavesNothingInTheDatabase()
    {
        var database = await AddDatabaseAsync("Sales");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Structures.SaveAsync(database, CreateStructure(), AnalyzedAt, new CancellationToken(true)));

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
        Assert.Equal(Describe(CreateStructure()), Describe((await Structures.GetAsync(second.Id!.Value))!));
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE name = 'Schemas'"));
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
        Assert.Empty(await Structures.GetTableCountsAsync());
        await SaveAsync(database, CreateStructure());
        Assert.Equal(4, (await Structures.GetTableCountsAsync())[database.Id!.Value]);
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

        var structure = (await Structures.GetAsync(1))!;
        Assert.Equal("Orders", Assert.Single(structure.Tables, table => table.SchemaName == "main").Name);
        Assert.Empty(structure.Views);
        Assert.Empty(structure.Procedures);
        Assert.Empty(structure.Functions);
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
        Assert.Equal(0, (await Structures.GetTableCountsAsync())[1]);
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
    }

    [Fact]
    public async Task SchemasOfThePreviousVersionBecomeTheNamesOfTheObjects()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261231215624_AddTriggerProperties", TestContext.Current.CancellationToken);
        }
        Read("""
            INSERT INTO DisplayModels (Id, Name) VALUES (1, 'File'), (2, 'Server');
            INSERT INTO Databases (Id, Name, ContributionId, IsAnalyzed, OwnDisplayModelId, DisplayModelId)
            VALUES (1, 'File', 'sqlite.database-analysis', 1, 1, 1), (2, 'Server', 'other', 1, 2, 2);
            INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES (1, 1, 0, 'main'), (2, 2, 1, 'main'), (3, 2, 0, 'dbo');
            INSERT INTO Tables (Id, SchemaId, Position, Name, SpecificProperties, PrimaryKeyProperties)
            VALUES (1, 1, 0, 'Orders', '[]', '[]'), (2, 2, 0, 'Orders', '[]', '[]'), (3, 3, 1, 'Lines', '[]', '[]'), (4, 3, 0, 'Orders', '[]', '[]');
            INSERT INTO Views (SchemaId, Position, Name, AreDependenciesKnown) VALUES (1, 0, 'Totals', 0), (3, 0, 'Totals', 0);
            INSERT INTO StoredProcedures (SchemaId, Position, Name, AreDependenciesKnown) VALUES (3, 0, 'Refresh', 0);
            INSERT INTO Functions (SchemaId, Position, Name, AreDependenciesKnown) VALUES (2, 0, 'GetTotal', 0);
            INSERT INTO SpecificKinds (Id, DatabaseId, Position, Name, PluralName, State) VALUES (1, 2, 0, 'Rule', 'Rules', 'Complete');
            INSERT INTO SpecificObjects (SpecificKindId, Position, SchemaName, Name, IsDefinitionReadable, Properties)
            VALUES (1, 0, '', 'Alone', 1, '[]'), (1, 1, 'dbo', 'Inside', 1, '[]');
            INSERT INTO FavoriteColumns (DisplayModelId, SchemaName, TableName, ColumnName) VALUES (1, 'main', 'Orders', 'Id'), (2, 'main', 'Orders', 'Id');
            INSERT INTO Perspectives (Id, DisplayModelId, Name) VALUES (1, 1, 'Sales'), (2, 2, 'Sales');
            INSERT INTO PerspectiveTables (PerspectiveId, Position, SchemaName, TableName) VALUES (1, 0, 'main', 'Orders'), (2, 0, 'main', 'Orders');
            INSERT INTO PerspectiveFavoriteColumns (PerspectiveId, SchemaName, TableName, ColumnName) VALUES (1, 'main', 'Orders', 'Id'), (2, 'main', 'Orders', 'Id');
            """);

        await PrepareAsync();

        var (file, server) = ((await Structures.GetAsync(1))!, (await Structures.GetAsync(2))!);
        Assert.Equal([(null, "Orders")], file.Tables.Select(table => (table.SchemaName, table.Name)));
        Assert.Equal([(null, "Totals")], file.Views.Select(view => (view.SchemaName, view.Name)));
        Assert.Equal([("dbo", "Orders"), ("dbo", "Lines"), ("main", "Orders")], server.Tables.Select(table => (table.SchemaName, table.Name)));
        Assert.Equal([("dbo", "Totals")], server.Views.Select(view => (view.SchemaName, view.Name)));
        Assert.Equal([("dbo", "Refresh")], server.Procedures.Select(procedure => (procedure.SchemaName, procedure.Name)));
        Assert.Equal([("main", "GetTotal")], server.Functions.Select(function => (function.SchemaName, function.Name)));
        Assert.Equal([(null, "Alone"), ("dbo", "Inside")], server.SpecificDatabaseObjects.Select(item => (item.SchemaName, item.Name)));
        Assert.Equal("-,main", Read("SELECT group_concat(IFNULL(SchemaName, '-'), ',' ORDER BY DisplayModelId) FROM FavoriteColumns"));
        foreach (var table in new[] { "PerspectiveTables", "PerspectiveFavoriteColumns" })
            Assert.Equal("-,main", Read($"SELECT group_concat(IFNULL(SchemaName, '-'), ',' ORDER BY PerspectiveId) FROM {table}"));
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE name = 'Schemas'"));
        Assert.Null(Read("SELECT * FROM pragma_foreign_key_check"));
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
    }

    [Fact]
    public async Task SameNameIsRefusedTwiceWithoutSchemaName()
    {
        var database = await AddDatabaseAsync("File");
        var tables = new[] { "Orders", "Orders" }.Select(name => Factory.CreateTable(null, name, [], null, [])).ToList();

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(database, Factory.CreateDatabaseStructure(tables, [], [], [])));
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

        var structure = (await Structures.GetAsync(1))!;
        var objects = new IDependentObject[] { Assert.Single(structure.Views), Assert.Single(structure.Procedures) };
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
        var refresh = Factory.CreateProcedure("archive", "Refresh",
            [
                Factory.CreateRoutineParameter("@Year", "smallint", RoutineParameterModeEnum.Input),
                Factory.CreateRoutineParameter("@Count", "int", RoutineParameterModeEnum.InputOutput),
                Factory.CreateRoutineParameter("@Code", "int", RoutineParameterModeEnum.Output)
            ], "CREATE PROCEDURE");
        var start = Factory.CreateProcedure("main", "Start", [], null);
        var compiled = Factory.CreateProcedure("main", "Compiled", [], null);
        compiled.DependenciesError = "no text";

        // Two procedures that call each other, and one of them calls itself.
        refresh.Dependencies = Factory.CreateDependencies([orders], [names], [start, refresh], [twice]);
        start.Dependencies = Factory.CreateDependencies([], [], [refresh], []);

        // Some columns, no column, a list that is not complete and a list never read.
        names.Dependencies.ColumnUsages.Add(customers, [customers.Columns[0]]);
        names.Dependencies.ColumnUsages.Add(archives, []);
        refresh.Dependencies.ColumnUsages.Add(orders, null);

        AddDetails(orders, names);
        AddSpecificDatabaseObjectProperties(orders);
        var replacement = Factory.CreateSpecificDatabaseObjectProperty("Completes", "main.Orders");
        replacement.ReplacesName = true;
        customers.SpecificDatabaseObjectProperties.Add(replacement);
        customers.PrimaryKey!.SpecificDatabaseObjectProperties.Add(replacement);
        orders.ForeignKeys[0].DeleteRule = ReferentialActionEnum.Cascade;
        orders.ForeignKeys[0].UpdateRule = ReferentialActionEnum.NoAction;

        var structure = Factory.CreateDatabaseStructure([orders, customers, archives, notes], [names, broken, both], [start, compiled, refresh], [twice, native, getTotal]);
        structure.UnreadParts = [Factory.CreateUnreadStructurePart(StructureKindEnum.Triggers, ReadingStateEnum.Partial, "One is encrypted.")];
        AddSpecificDatabaseObjects(structure, orders, names);
        return structure;
    }

    private void AddDetails(ITable table, IView view)
    {
        table.Columns[0].ColumnDefault = "((1))";
        table.Columns[0].IsAutoIncrement = true;
        table.Columns[1].IsGenerated = true;
        table.Columns[1].GenerationExpression = "[Number] * 2";

        // The order of the columns is not the one of the table, and one is an expression.
        var index = Factory.CreateIndex("IX_Year", true, [Factory.CreateIndexColumn(table.Columns[1], null, true),
            Factory.CreateIndexColumn(null, "lower(x)", false), Factory.CreateIndexColumn(table.Columns[0], null, false)]);
        index.IsFiltered = true;
        index.FilterCondition = "[Year] > 1";
        index.Definition = "CREATE INDEX";
        table.Indexes = [index, Factory.CreateIndex("IX_Empty", false, [])];
        view.Indexes.Add(Factory.CreateIndex("IX_Year", false, [Factory.CreateIndexColumn(view.Columns[1], null, false)]));

        var named = Factory.CreateUniqueConstraint("UQ", [table.Columns[2], table.Columns[0]]);
        table.UniqueConstraints = [named, Factory.CreateUniqueConstraint(null, [table.Columns[0]]), Factory.CreateUniqueConstraint(null, [table.Columns[1]])];
        table.CheckConstraints = [Factory.CreateCheckConstraint("CK", "([Year] > 1)"), Factory.CreateCheckConstraint(null, null)];

        var trigger = Factory.CreateTrigger("TR", TriggerActionTimingEnum.After, [TriggerEventEnum.Update, TriggerEventEnum.Insert], "CREATE TRIGGER");
        trigger.IsEnabled = false;
        table.Triggers = [trigger, Factory.CreateTrigger("Unknown", null, [], null)];
        view.Triggers.Add(Factory.CreateTrigger("TR", TriggerActionTimingEnum.InsteadOf, [TriggerEventEnum.Delete], null));
    }

    // A different value for each object, and one object of each sort without any.
    private void AddSpecificDatabaseObjectProperties(ITable table)
    {
        ISpecificDetails[] owners = [table, table.PrimaryKey!, table.Columns[0], table.ForeignKeys[0], table.Indexes[0], table.UniqueConstraints[0], table.CheckConstraints[0], table.Triggers[0]];
        foreach (var (position, owner) in owners.Index())
        {
            var hidden = Factory.CreateSpecificDatabaseObjectProperty("Hidden", null);
            hidden.IsReadable = false;
            var sql = Factory.CreateSpecificDatabaseObjectProperty("Condition", $"(x > 'é{position}')");
            sql.IsSql = true;
            sql.IsMinor = true;
            owner.SpecificDatabaseObjectProperties = [sql, hidden];
        }
    }

    // One object of the database itself, one of a table and one of a view, then a type without object.
    private void AddSpecificDatabaseObjects(IDatabaseStructure structure, ITable table, IView view)
    {
        var hidden = Factory.CreateSpecificDatabaseObjectProperty("Hidden", null);
        hidden.IsReadable = false;
        var sql = Factory.CreateSpecificDatabaseObjectProperty("Condition", "(x > 'é')");
        sql.IsSql = true;
        sql.IsMinor = true;
        var free = Factory.CreateSpecificDatabaseObject("Rule", "main", "Free", [sql, hidden], "CREATE RULE");
        var ofTable = Factory.CreateSpecificDatabaseObject("Rule", null, "Same", [], null);
        ofTable.Table = table;
        ofTable.IsDefinitionReadable = false;
        var ofView = Factory.CreateSpecificDatabaseObject("Rule", null, "Same", [], null);
        ofView.View = view;
        structure.SpecificDatabaseObjects = [free, ofTable, ofView];
        structure.SpecificDatabaseObjectReadings =
        [
            Factory.CreateSpecificDatabaseObjectReading("Rule", "Rules", ReadingStateEnum.Partial, "One is hidden."),
            Factory.CreateSpecificDatabaseObjectReading("Alias", "Aliases", ReadingStateEnum.Complete, null)
        ];
    }

    private static string DescribeSpecificDatabaseObject(ISpecificDatabaseObject item) =>
        $"{item.SpecificDatabaseObjectType} {item.SchemaName}.{item.Name} of {item.Table?.Name}{item.View?.Name} {item.Definition} {item.IsDefinitionReadable}" + DescribeProperties(item.Properties);

    private static string DescribeProperties(IList<ISpecificDatabaseObjectProperty> properties) =>
        string.Concat(properties.Select(property => $" {property.Name}={property.Value} {property.IsReadable} {property.IsSql} {property.IsMinor} {property.ReplacesName}"));

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            DescribeTables(structure),
            .. structure.SpecificDatabaseObjects.Select(DescribeSpecificDatabaseObject),
            .. structure.SpecificDatabaseObjectReadings.Select(item => $"{item.SpecificDatabaseObjectType} {item.SpecificDatabaseObjectTypePluralName} {item.State} {item.Reason}"),
            .. structure.UnreadParts?.Select(item => $"{item.Part} {item.State} {item.Reason}") ?? ["old"],
            .. structure.Views.Select(view => $"{view.SchemaName}.{view.Name} {view.Definition}"
                + string.Concat(view.Columns.Select(column => $" {column.Name} {column.DataType} {column.IsNullable}"))
                + DescribeIndexes(view.Indexes) + DescribeTriggers(view.Triggers) + DescribeDependencies(view)),
            .. structure.Procedures.Select(procedure =>
                $"{procedure.SchemaName}.{procedure.Name} {procedure.Definition}"
                + string.Concat(procedure.Parameters.Select(parameter => $" {parameter.Name} {parameter.DataType} {parameter.Mode}"))
                + DescribeDependencies(procedure)),
            .. structure.Functions.Select(function =>
                $"{function.SchemaName}.{function.Name} {function.Definition}{DescribeDependencies(function)}")
        ]);

    private static string DescribeDependencies(IDependentObject source) => source.Dependencies is not { } dependencies
        ? $" unknown {source.DependenciesError}"
        : string.Concat(dependencies.Tables.Select(table => $" {table.SchemaName}.{table.Name}"
            + (dependencies.ColumnUsages.TryGetValue(table, out var columns) ? $"({(columns is null ? "?" : string.Join(", ", columns.Select(column => column.Name)))})" : "")))
            + string.Concat(dependencies.Views.Select(used => $" view {used.SchemaName}.{used.Name}"))
            + string.Concat(dependencies.Procedures.Select(used => $" procedure {used.SchemaName}.{used.Name}"))
            + string.Concat(dependencies.Functions.Select(used => $" function {used.SchemaName}.{used.Name}"));

    private static string DescribeIndexes(IList<IIndex> indexes) => string.Concat(indexes.Select(index =>
        $" index {index.Name} {index.IsUnique} {index.IsFiltered} {index.FilterCondition} {index.Definition}{DescribeProperties(index.SpecificDatabaseObjectProperties)}"
            + string.Concat(index.Columns.Select(item => $" {item.Column?.Name} {item.Expression} {item.IsDescending}"))));

    private static string DescribeTriggers(IList<ITrigger> triggers) => string.Concat(triggers.Select(trigger =>
        $" trigger {trigger.Name} {trigger.ActionTiming} {string.Join("+", trigger.Events)} {trigger.IsEnabled} {trigger.Definition}{DescribeProperties(trigger.SpecificDatabaseObjectProperties)}"));

    private static string DescribeTables(IDatabaseStructure structure) => string.Join("\n",
        from table in structure.Tables
        select $"{table.SchemaName}.{table.Name}{DescribeProperties(table.SpecificDatabaseObjectProperties)}{DescribeProperties(table.PrimaryKey?.SpecificDatabaseObjectProperties ?? [])}"
            + $" [{string.Join(", ", table.Columns.Select(column => $"{column.Name} {column.DataType} {column.IsNullable}"
                + $" {column.ColumnDefault} {column.IsGenerated} {column.GenerationExpression} {column.IsAutoIncrement}{DescribeProperties(column.SpecificDatabaseObjectProperties)}"))}]"
            + DescribeIndexes(table.Indexes) + DescribeTriggers(table.Triggers)
            + string.Concat(table.UniqueConstraints.Select(item => $" unique {item.Name} {string.Join(", ", item.Columns.Select(column => column.Name))}{DescribeProperties(item.SpecificDatabaseObjectProperties)}"))
            + string.Concat(table.CheckConstraints.Select(item => $" check {item.Name} {item.CheckClause}{DescribeProperties(item.SpecificDatabaseObjectProperties)}"))
            + $" {table.PrimaryKey?.Name}({string.Join(", ", table.PrimaryKey?.Columns.Select(column => column.Name) ?? [])})"
            + string.Concat(table.ForeignKeys.Select(key => $" {key.Name} {key.DeleteRule} {key.UpdateRule}{DescribeProperties(key.SpecificDatabaseObjectProperties)}->{key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $"({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.ReferencingColumn.Name}={pair.ReferencedColumn.Name}"))})")));

    [Fact]
    public async Task AnalysisOfThePreviousVersionDoesNotSayThatThereIsNoDetail()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261229142553_AddLastOpeningDate", TestContext.Current.CancellationToken);
        }
        Read("INSERT INTO Databases (Id, Name, IsAnalyzed) VALUES (1, 'Sales', 1)");
        Read("INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES (1, 1, 0, 'dbo')");
        Read("INSERT INTO Tables (Id, SchemaId, Position, Name, PrimaryKeyName) VALUES (1, 1, 0, 'Orders', 'PK')");
        Read("INSERT INTO Columns (Id, TableId, Position, Name, DataType, IsNullable, PrimaryKeyPosition) VALUES (1, 1, 0, 'Id', 'int', 0, 0)");
        Read("INSERT INTO ForeignKeys (Id, TableId, Position, Name, ReferencedTableId) VALUES (1, 1, 0, 'FK', 1)");
        Read("INSERT INTO ForeignKeyColumns (ForeignKeyId, Position, SourceColumnId, ReferencedColumnId) VALUES (1, 0, 1, 1)");

        await PrepareAsync();
        var structure = (await Structures.GetAsync(1))!;
        Assert.Null(structure.UnreadParts);
        Assert.Empty(structure.SpecificDatabaseObjects);
        Assert.Empty(structure.SpecificDatabaseObjectReadings);
        var table = Assert.Single(structure.Tables);
        Assert.Equal((null, null), (table.ForeignKeys[0].DeleteRule, table.ForeignKeys[0].UpdateRule));
        Assert.Empty(table.Indexes);
        Assert.All<ISpecificDetails>([table, table.PrimaryKey!, table.Columns[0], table.ForeignKeys[0]], item => Assert.Empty(item.SpecificDatabaseObjectProperties));

        // A new analysis then completes it.
        await SaveAsync(Assert.Single(await Repository.GetAllAsync()), CreateStructure());
        Assert.Single((await Structures.GetAsync(1))!.UnreadParts!);
    }

    [Fact]
    public async Task TableRecognizedByAnotherOneInThePreviousVersionKeepsIt()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20270102125305_RemoveSchemas", TestContext.Current.CancellationToken);
        }
        Read("""
            INSERT INTO DisplayModels (Id, Name) VALUES (1, 'Server');
            INSERT INTO Databases (Id, Name, ContributionId, IsAnalyzed, OwnDisplayModelId, DisplayModelId) VALUES (1, 'Server', 'other', 1, 1, 1);
            INSERT INTO Tables (Id, DatabaseId, Position, Name, CreatedFor, SpecificProperties, PrimaryKeyProperties)
            VALUES (1, 1, 0, 'Orders', NULL, '[{"Name":"Detail","Value":null,"IsReadable":true,"IsSql":false,"IsMinor":false}]', '[]'), (2, 1, 1, 'Generated_1', 'main.Orders', '[]', '[]');
            """);

        await PrepareAsync();

        var structure = (await Structures.GetAsync(1))!;
        Assert.False(Assert.Single(structure.Tables[0].SpecificDatabaseObjectProperties).ReplacesName);
        var property = Assert.Single(structure.Tables[1].SpecificDatabaseObjectProperties);
        Assert.Equal(("CreatedFor", "main.Orders", true), (property.Name, property.Value, property.ReplacesName));

        // The next save writes it with the other properties.
        await SaveAsync(Assert.Single(await Repository.GetAllAsync()), structure);
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM Tables WHERE PreviousCreatedFor IS NOT NULL"));
        Assert.True(Assert.Single((await Structures.GetAsync(1))!.Tables[1].SpecificDatabaseObjectProperties).ReplacesName);
    }

    [Fact]
    public async Task NameThatThePreviousVersionSavedAsGeneratedStaysGenerated()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20270102125305_RemoveSchemas", TestContext.Current.CancellationToken);
        }
        Read("""
            INSERT INTO DisplayModels (Id, Name) VALUES (1, 'Server');
            INSERT INTO Databases (Id, Name, ContributionId, IsAnalyzed, OwnDisplayModelId, DisplayModelId) VALUES (1, 'Server', 'other', 1, 1, 1);
            INSERT INTO Tables (Id, DatabaseId, Position, Name, PrimaryKeyName, IsPrimaryKeyNameGenerated, SpecificProperties, PrimaryKeyProperties) VALUES (1, 1, 0, 'Orders', 'PK_1', 1, '[]', '[]');
            INSERT INTO Columns (Id, TableId, Position, Name, DataType, IsNullable, PrimaryKeyPosition, SpecificProperties) VALUES (1, 1, 0, 'Id', 'int', 0, 0, '[]');
            INSERT INTO UniqueConstraints (Id, TableId, Position, Name, IsNameGenerated, SpecificProperties) VALUES (1, 1, 0, 'UQ_1', 1, '[]'), (2, 1, 1, 'UQ_Orders', 0, '[]'), (3, 1, 2, 'UQ_Unknown', NULL, '[]');
            """);

        await PrepareAsync();

        var structure = (await Structures.GetAsync(1))!;
        Check(structure.Tables[0]);

        // The next save writes it with the other properties.
        await SaveAsync(Assert.Single(await Repository.GetAllAsync()), structure);
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM UniqueConstraints WHERE IsNameGenerated IS NOT NULL"));
        Check((await Structures.GetAsync(1))!.Tables[0]);

        static void Check(ITable table)
        {
            Assert.True(Assert.Single(table.PrimaryKey!.SpecificDatabaseObjectProperties).ReplacesName);
            Assert.Equal([true, false, false], table.UniqueConstraints.Select(constraint => constraint.SpecificDatabaseObjectProperties.Any(property => property.ReplacesName)));
        }
    }

    [Fact]
    public async Task TriggerWithAnUnknownEventAsksForANewAnalysisOfItsDatabaseOnly()
    {
        await using (var context = new ApplicationDbContext(new DbContextOptionsBuilder()
            .UseSqlite(ApplicationDbContext.GetConnectionString(DatabasePath)).Options))
        {
            await context.Database.MigrateAsync("20261230192450_ProtectSqlTexts", TestContext.Current.CancellationToken);
        }
        foreach (var (id, events) in new[] { (1, """["Insert","Truncate"]"""), (2, """["Update","Insert"]""") })
        {
            Read($"INSERT INTO DisplayModels (Id, Name) VALUES ({id}, 'Model {id}'); INSERT INTO Databases (Id, Name, IsAnalyzed, OwnDisplayModelId, DisplayModelId) VALUES ({id}, 'Sales {id}', 1, {id}, {id})");
            Read($"INSERT INTO Schemas (Id, DatabaseId, Position, Name) VALUES ({id}, {id}, 0, 'dbo')");
            Read($"INSERT INTO Views (Id, SchemaId, Position, Name, AreDependenciesKnown) VALUES ({id}, {id}, 0, 'Totals', 0)");
            Read($"INSERT INTO Triggers (ViewId, Position, Name, Timing, Events, IsEnabled) VALUES ({id}, 0, 'TR', 'After', '{events}', 1)");
            foreach (var kind in new[] { "Tables", "Views", "StoredProcedures", "Functions", "ColumnDefaults", "ComputedColumns", "AutoIncrements", "ForeignKeyRules", "Indexes",
                "UniqueConstraints", "CheckConstraints", "Triggers", "SpecificObjects", "SpecificProperties" })
                Read($"INSERT INTO StructureReadings (DatabaseId, Kind, State, Reason) VALUES ({id}, '{kind}', {(kind == "ComputedColumns" ? "'Partial', 'Unknown text.'" : "'Complete', NULL")})");
        }

        await PrepareAsync();

        var (changed, same) = ((await Structures.GetAsync(1))!, (await Structures.GetAsync(2))!);
        Assert.Equal([TriggerEventEnum.Insert], changed.Views[0].Triggers[0].Events);
        Assert.Null(changed.UnreadParts);
        Assert.Equal([TriggerEventEnum.Update, TriggerEventEnum.Insert], same.Views[0].Triggers[0].Events);
        Assert.Equal((StructureKindEnum.GeneratedColumns, ReadingStateEnum.Partial, "Unknown text."),
            (Assert.Single(same.UnreadParts!).Part, same.UnreadParts![0].State, same.UnreadParts[0].Reason));
        Assert.Empty(same.Views[0].Triggers[0].SpecificDatabaseObjectProperties);
        Assert.Single(Directory.GetFiles(Folder, "*.bak"));
    }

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
        Assert.Equal(Describe(CreateStructure()), Describe((await Structures.GetAsync(edited.Id!.Value))!));
        Assert.Single(await perspectives.GetAllAsync(edited));
        Assert.Single(await favorites.GetAllAsync(edited));

        await Repository.SaveOpeningAsync(edited, AnalyzedAt.AddHours(1));
        Assert.Equal(AnalyzedAt.AddHours(1), (await Repository.GetAllAsync()).Single(item => item.Id == edited.Id).LastOpenedAt);

        await Repository.DeleteAsync(edited);
        Assert.Equal("Stock", Assert.Single(await Repository.GetAllAsync()).Name);
        Assert.Equal(Describe(CreateStructure()), Describe((await Structures.GetAsync(other.Id!.Value))!));
        // The database that remains keeps its two tables of details: two indexes, one of a view, and so on.
        Assert.Equal((3L, 3L, 3L, 2L), (Read("SELECT COUNT(*) FROM Indexes"), Read("SELECT COUNT(*) FROM Triggers"),
            Read("SELECT COUNT(*) FROM UniqueConstraints"), Read("SELECT COUNT(*) FROM CheckConstraints")));
        Assert.Equal((2L, 3L), (Read("SELECT COUNT(*) FROM SpecificDatabaseObjectReadings"), Read("SELECT COUNT(*) FROM SpecificDatabaseObjects")));
        foreach (var table in new[] { "Perspectives", "PerspectiveTables", "PerspectiveFavoriteColumns", "FavoriteColumns" })
            Assert.Equal(1L, Read($"SELECT COUNT(*) FROM {table}"));
        Assert.Equal(0L, Read("SELECT COUNT(*) FROM sqlite_master WHERE name = 'Schemas'"));
        Assert.Null(Read("SELECT * FROM pragma_foreign_key_check"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.DeleteAsync(edited));
    }

    private async Task<IDatabase> AddDatabaseAsync(string name)
    {
        await PrepareAsync();
        var database = Factory.CreateDatabase(null, name, null, null, null);
        Assert.True(await Repository.AddAsync(database));
        return database;
    }

    private async Task PrepareAsync() =>
        Assert.Null(await Services.GetRequiredService<IApplicationStorage>().PrepareAsync());

    private Task SaveAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset? analyzedAt = null) =>
        Structures.SaveAsync(database, structure, analyzedAt ?? AnalyzedAt, TestContext.Current.CancellationToken);

    private void CheckNothingIsSaved()
    {
        foreach (var table in new[] { "Tables", "Columns", "ForeignKeys", "ForeignKeyColumns", "Views", "ViewColumns", "ViewDependencies", "StoredProcedures", "ProcedureParameters", "StoredProcedureDependencies", "Functions", "FunctionDependencies" })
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

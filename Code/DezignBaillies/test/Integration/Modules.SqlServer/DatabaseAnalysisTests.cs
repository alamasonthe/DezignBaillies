using System.Diagnostics;
using DezignBaillies.Application;
using DezignBaillies.Contracts.Structure;
using SqlServer;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class DatabaseAnalysisTests(TemporaryServer server)
{
    private TestLogger Logger { get; set; } = new();
    private DatabaseAnalysis Analysis => new(new EntityFactory(), Logger);

    [Fact]
    public async Task CompleteStructureIsRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings().ToJson());

        Assert.Equal("""
            archive.Customers: Id int, OriginId int
              FK_Origin -> sales.Customers (OriginId = Id)
            dbo.Prices: Id int, StartsAt datetime2(7), EndsAt datetime2(7); key Id
            dbo.PricesHistory: Id int, StartsAt datetime2(7), EndsAt datetime2(7)
            sales.Customers: Id int, Code Code, Name nvarchar(50), Notes varchar(max)?, SponsorId int?; key Id
              FK_Sponsor -> sales.Customers (SponsorId = Id)
            sales.Order ]lines: OrderNumber int, OrderYear smallint, Line int
              FK_Lines_Orders -> sales.Orders (OrderYear = Year, OrderNumber = Number)
            sales.Orders: Number int, Year smallint, Price decimal(10,2), Tax numeric(12,3)?, Place geography?, CreatedAt datetime2(3); key Year, Number
            view dbo.CustomerNames: Name nvarchar(50), Code Code, Twice int?
            view reports.Secret: Number int
            procedure reports.Hidden: 
            procedure sales.AddOrder: @Code Code Input, @Price decimal(10,2) Input, @Lines Lines Input, @Number int InputOutput, @Rows cursor InputOutput
            """, Describe(structure), ignoreLineEndingDifferences: true);
        Assert.Equal("PK_Orders", structure.Schemas.Single(schema => schema.Name == "sales").Tables.Single(table => table.Name == "Orders").PrimaryKey!.Name);
        Assert.Equal(["archive", "dbo", "sales", "reports"], structure.Schemas.Select(schema => schema.Name));
        Assert.Equal("CREATE VIEW dbo.CustomerNames AS SELECT Name, Code, Id * 2 AS Twice FROM sales.Customers",
            structure.Schemas.SelectMany(schema => schema.Views).Single(view => view.Name == "CustomerNames").Definition);
        Assert.StartsWith("CREATE PROCEDURE sales.AddOrder",
            structure.Schemas.SelectMany(schema => schema.StoredProcedures).Single(procedure => procedure.Name == "AddOrder").Definition);

        // The two encrypted definitions give one message.
        Assert.Contains("cannot be read (2)", Assert.Single(Logger.Messages));
    }

    [Fact]
    public async Task LimitedLoginReadsWhatItCanSeeAndIsWarned()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings().ToJson());

        Assert.Equal(["archive.Customers", "sales.Orders"],
            structure.Schemas.SelectMany(schema => schema.Tables).Select(table => $"{table.SchemaName}.{table.Name}"));
        var view = Assert.Single(structure.Schemas.SelectMany(schema => schema.Views));
        Assert.Equal("CustomerNames", view.Name);
        Assert.Equal(["Name", "Code", "Twice"], view.Columns.Select(column => column.Name));
        Assert.Null(view.Definition);
        Assert.Null(view.Dependencies);
        Assert.StartsWith("The login needs", view.DependenciesError);
        Assert.Contains(Logger.Messages, message => message.Contains("tables used by the views, the stored procedures and the functions cannot be read"));
        var procedure = Assert.Single(structure.Schemas.SelectMany(schema => schema.StoredProcedures));
        Assert.Equal("AddOrder", procedure.Name);
        Assert.Equal(5, procedure.Parameters.Count);
        Assert.Null(procedure.Definition);
        Assert.Null(procedure.Dependencies);
        Assert.StartsWith("The login needs", procedure.DependenciesError);

        Assert.Contains(Logger.Messages, message => message.Contains("Some objects may be missing"));
        Assert.Contains(Logger.Messages, message => message.Contains("cannot be read (2)"));
        Assert.Contains(Logger.Messages, message => message.Contains("'FK_Origin' of table 'Customers' ignored"));
        Assert.DoesNotContain(Logger.Messages, message => message.Contains(server.Password));
    }

    [Fact]
    public async Task TablesAndViewsUsedByEachViewAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Links").ToJson());

        Assert.Equal("""
            dbo.Bound: dbo.Orders
            dbo.Broken:
            dbo.Constant:
            dbo.CountsOnly: dbo.Orders
            dbo.Direct: dbo.Customers, dbo.Orders
            dbo.Doubled: dbo.Customers
            dbo.Everything: dbo.Customers, dbo.Orders
            dbo.Functions: dbo.Orders; ; ; dbo.Lines, dbo.Twice
            dbo.Methods: dbo.Orders
            dbo.Nested: sales.Customers; dbo.Direct, sales.Names
            dbo.OtherDatabase:
            dbo.SameDatabase: dbo.Orders
            dbo.Synonyms: dbo.Customers
            dbo.UsesFunctions: dbo.Orders; ; ; dbo.Found, dbo.Loops, sales.CountCustomers
            sales.Names: sales.Customers
            """, DescribeLinks(structure.Schemas.SelectMany(schema => schema.Views)),
            ignoreLineEndingDifferences: true);

        // Views: two references to the other database and a missing table.
        // Procedures: the missing objects of "Late", then the references of "OtherPlaces" to the other database.
        // Functions: the missing one of "Outside".
        Assert.Contains("(6)", Assert.Single(Logger.Messages, message => message.Contains("used by the views, the stored procedures and the functions are ignored")));

        // The links lead to the objects of the structure.
        var nested = structure.Schemas.SelectMany(schema => schema.Views).Single(view => view.Name == "Nested");
        Assert.All(nested.Dependencies!.Tables, table => Assert.Contains(table, structure.Schemas.SelectMany(schema => schema.Tables)));
        Assert.All(nested.Dependencies.Views, view => Assert.Contains(view, structure.Schemas.SelectMany(schema => schema.Views)));
    }

    [Fact]
    public async Task ColumnsUsedInEachTableAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Links").ToJson());

        // Unknown: a synonym, a statement with a temporary table, an INSERT without list, a TRUNCATE and an object that no longer compiles.
        // "Doubled" uses the same table through a synonym too. "Everything" has a calculation, a condition and an order.
        Assert.Equal("""
            dbo.Bound: Orders(Id, CustomerId)
            dbo.CountsOnly: Orders()
            dbo.Direct: Customers(Id), Orders(Id, CustomerId)
            dbo.Doubled: Customers(?)
            dbo.Everything: Customers(Id), Orders(Id, CustomerId, Place)
            dbo.Functions: Orders(Id)
            dbo.Hidden: Orders(Id)
            dbo.InsertsAll: Orders(Id, CustomerId), Target(?)
            dbo.Late: Later(?)
            dbo.LateLines: Later(Id)
            dbo.Leaf: Customers(Id)
            dbo.Lines: Customers(Id)
            dbo.Loops: Target()
            dbo.Merges: Customers(?), Target(Id)
            dbo.Methods: Orders(Place)
            dbo.Nested: Customers(Id)
            dbo.Numbered: Orders(Id)
            dbo.OtherPlaces: Orders(Id)
            dbo.RecursiveCaller: Target(Id)
            dbo.SameDatabase: Orders(Id)
            dbo.Synonyms: Customers(?)
            dbo.Temporary: Orders(?)
            dbo.UsesFunctions: Orders(Id)
            dbo.Writes: Customers(Id), Later(?), Orders(), Target(?)
            sales.CountCustomers: Customers()
            sales.Leaf: Customers(Id)
            sales.Names: Customers(Id)
            """, DescribeColumns(structure), ignoreLineEndingDifferences: true);
        Assert.Contains(Logger.Messages, message => message.Contains("The columns used by some views, stored procedures or functions cannot be read (1)"));
    }

    [Fact]
    public async Task TablesViewsAndProceduresUsedByEachProcedureAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Links").ToJson());

        Assert.Equal("""
            dbo.CallsFunctions: ; ; ; dbo.LateLines, dbo.Loops, dbo.Twice
            dbo.CallsSynonyms: ; ; sales.Leaf
            dbo.CallsWithoutSchema: ; ; dbo.Leaf
            dbo.Dynamic:
            dbo.Hidden: dbo.Orders
            dbo.InsertsAll: dbo.Orders, dbo.Target
            dbo.Late: dbo.Later; ; dbo.LaterLeaf
            dbo.LaterLeaf:
            dbo.Leaf: dbo.Customers
            dbo.Merges: dbo.Customers, dbo.Target
            dbo.Numbered: dbo.Orders
            dbo.OtherPlaces: dbo.Orders; ; dbo.Leaf
            dbo.Recursive: ; ; dbo.Recursive, dbo.RecursiveCaller
            dbo.RecursiveCaller: dbo.Target; ; dbo.Recursive
            dbo.System:
            dbo.Temporary: dbo.Orders
            dbo.Writes: dbo.Later, dbo.Orders, dbo.Target, sales.Customers; dbo.Direct
            sales.CallsWithoutSchema: ; ; dbo.Leaf
            sales.Leaf: sales.Customers
            """, DescribeLinks(structure.Schemas.SelectMany(schema => schema.StoredProcedures)),
            ignoreLineEndingDifferences: true);

        var procedures = structure.Schemas.SelectMany(schema => schema.StoredProcedures).ToList();
        Assert.All(procedures.SelectMany(procedure => procedure.Dependencies!.StoredProcedures), called => Assert.Contains(called, procedures));
    }

    [Fact]
    public async Task TablesViewsAndFunctionsUsedByEachFunctionAreRead()
    {
        var structure = await Analysis.ExtractStructureAsync(server.CreateSettings("Links").ToJson());

        var functions = structure.Schemas.SelectMany(schema => schema.Functions).ToList();
        Assert.Equal("""
            dbo.Found: ; dbo.Direct; ; dbo.Lines
            dbo.LateLines: dbo.Later
            dbo.Lines: dbo.Customers
            dbo.Loops: dbo.Target; ; ; dbo.Loops
            dbo.Outside:
            dbo.Twice:
            sales.CountCustomers: sales.Customers
            """, DescribeLinks(functions), ignoreLineEndingDifferences: true);
        Assert.StartsWith("CREATE FUNCTION dbo.Twice", functions.Single(function => function.Name == "Twice").Definition);
        Assert.Null(functions.Single(function => function.Name == "Loops").Definition);
        Assert.Contains(functions.Single(function => function.Name == "Lines"),
            structure.Schemas.SelectMany(schema => schema.Views).Single(view => view.Name == "Functions").Dependencies!.Functions);
    }

    // Tables; views; procedures; functions.
    private static string DescribeColumns(IDatabaseStructure structure) => string.Join("\n", structure.Schemas
        .SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions))
        .Where(source => source.Dependencies?.Tables.Count > 0)
        .Select(source => $"{source.SchemaName}.{source.Name}: " + string.Join(", ", source.Dependencies!.Tables
            .Select(table => $"{table.Name}({(source.Dependencies.UsedColumns[table] is { } columns ? string.Join(", ", columns.Select(column => column.Name)) : "?")})")
            .Order(StringComparer.Ordinal)))
        .Order(StringComparer.Ordinal));

    private static string DescribeLinks(IEnumerable<IDependentObject> sources) => string.Join("\n", sources
        .Select(source => ($"{source.SchemaName}.{source.Name}: " + string.Join("; ",
            GetNames(source.Dependencies!.Tables.Select(table => (table.SchemaName, table.Name))),
            GetNames(source.Dependencies.Views.Select(used => (used.SchemaName, used.Name))),
            GetNames(source.Dependencies.StoredProcedures.Select(used => (used.SchemaName, used.Name))),
            GetNames(source.Dependencies.Functions.Select(used => (used.SchemaName, used.Name))))).TrimEnd(' ', ';'))
        .Order(StringComparer.Ordinal));

    private static string GetNames(IEnumerable<(string Schema, string Name)> items) =>
        string.Join(", ", items.Select(item => $"{item.Schema}.{item.Name}").Order(StringComparer.Ordinal));

    [Fact]
    public async Task RefusedCatalogDoesNotStopTheAnalysis()
    {
        // This login has the VIEW DEFINITION permission, but cannot select the catalog of the dependencies.
        var structure = await Analysis.ExtractStructureAsync(server.CreateLimitedSettings("Links").ToJson());

        Assert.Equal(5, structure.Schemas.Sum(schema => schema.Tables.Count));
        Assert.All(structure.Schemas.SelectMany(schema => schema.Views.Concat<IDependentObject>(schema.StoredProcedures).Concat(schema.Functions)),
            item => Assert.StartsWith("The login needs", item.DependenciesError));
        Assert.Single(Logger.Messages, message => message.Contains("tables used by the views, the stored procedures and the functions cannot be read"));
    }

    [Fact]
    public async Task OnlyTheDatabasesOfTheLoginAreListed()
    {
        Assert.Equal(["Details", "Links", "Shop"], await ServerConnection.GetDatabaseNamesAsync(server.CreateLimitedSettings().ToJson()));
    }

    [Fact]
    public async Task ConnectionSucceedsWithEachLocalAuthentication()
    {
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(server.CreateSettings().ToJson()));
        Assert.Equal((true, null), await Analysis.TryConnectionAsync(server.CreateLimitedSettings().ToJson()));
    }

    [Fact]
    public async Task FailuresAreExplainedWithoutThePassword()
    {
        var wrongPassword = server.CreateLimitedSettings();
        wrongPassword.Password = "Wrong-Secret";
        Assert.Contains("refused the login", await GetErrorAsync(wrongPassword));

        Assert.Contains("'Missing' does not exist", await GetErrorAsync(server.CreateSettings("Missing")));
        Assert.Equal("Enter the database.", await GetErrorAsync(server.CreateSettings("")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Analysis.ExtractStructureAsync(wrongPassword.ToJson()));
        Assert.DoesNotContain("Wrong-Secret", error.ToString());
    }

    [Fact]
    public async Task UnreachableServerIsReportedInTime()
    {
        var watch = Stopwatch.StartNew();
        var error = await GetErrorAsync(new ConnectionSettings { Server = "tcp:server.invalid", Database = "Sales", ConnectTimeout = 2 });

        Assert.Contains("SQL Server", error);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
    }

    private async Task<string> GetErrorAsync(ConnectionSettings settings)
    {
        var (success, errorMessage) = await Analysis.TryConnectionAsync(settings.ToJson());
        Assert.False(success);
        Assert.DoesNotContain("Wrong-Secret", errorMessage);
        return errorMessage!;
    }

    private static string Describe(IDatabaseStructure structure) => string.Join("\n",
        [
            DescribeTables(structure),
            .. structure.Schemas.SelectMany(schema => schema.Views).Select(view => $"view {view.SchemaName}.{view.Name}: {Describe(view.Columns)}"),
            .. structure.Schemas.SelectMany(schema => schema.StoredProcedures)
                .OrderBy(procedure => procedure.SchemaName)
                .Select(procedure => $"procedure {procedure.SchemaName}.{procedure.Name}: "
                    + string.Join(", ", procedure.Parameters.Select(parameter => $"{parameter.Name} {parameter.DataType} {parameter.Direction}")))
        ]);

    private static string Describe(IList<IColumn> columns) =>
        string.Join(", ", columns.Select(column => $"{column.Name} {column.DataType}{(column.IsNullable ? "?" : "")}"));

    private static string DescribeTables(IDatabaseStructure structure) => string.Join("\n",
        from schema in structure.Schemas
        from table in schema.Tables
        select $"{schema.Name}.{table.Name}: "
            + Describe(table.Columns)
            + (table.PrimaryKey is null ? "" : $"; key {string.Join(", ", table.PrimaryKey.Columns.Select(column => column.Name))}")
            + string.Concat(table.ForeignKeys.Select(key => $"\n  {key.Name} -> {key.ReferencedTable.SchemaName}.{key.ReferencedTable.Name}"
                + $" ({string.Join(", ", key.ColumnPairs.Select(pair => $"{pair.SourceColumn.Name} = {pair.ReferencedColumn.Name}"))})")));
}

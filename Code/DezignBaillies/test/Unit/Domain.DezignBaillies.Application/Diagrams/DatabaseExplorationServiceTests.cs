using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Databases;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Display;
using DezignBaillies.Contracts.Persistence;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DatabaseExplorationServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private RepositoryStub Repository { get; set; } = new();
    private ISet<(string SchemaName, string TableName, string ColumnName)> Favorites { get; set; } = new HashSet<(string SchemaName, string TableName, string ColumnName)>();
    private TestSettingsStorage Settings { get; set; } = new();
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
            Factory.CreateSchema(1, "dbo", [.. Tables.Values], [Factory.CreateView("dbo", "Totals", [], null)], [], []),
            Factory.CreateSchema(2, "empty", [], [], [], [])]);
    }

    [Theory]
    [InlineData("Invoice", "InvoiceLine Invoice Customer", "InvoiceLine-Invoice Invoice-Customer")]
    [InlineData("Employee", "Employee", "Employee-Employee")]
    [InlineData("Left", "Left Right", "Left-Right Right-Left")]
    [InlineData("Log", "Log", "")]
    public void TableIsShownWithItsDirectNeighborsInBothDirections(string start, string tables, string keys)
    {
        var result = CreateService().GetContent(Structure, CreateService().Start(Tables[start]), ColumnDisplayEnum.All, Favorites).Structure;
        var schema = Assert.Single(result.Schemas);
        Assert.Equal((1, "dbo", 0), (schema.Id, schema.Name, schema.Views.Count));
        Assert.Equal(tables, string.Join(' ', schema.Tables.Select(table => table.Name)));

        // The other foreign keys stay too, so their columns are marked.
        Assert.All(schema.Tables, table => Assert.Equal(Tables[table.Name].ForeignKeys.Count, table.ForeignKeys.Count));
        var links = schema.Tables.SelectMany(table => table.ForeignKeys)
            .Where(key => schema.Tables.Any(table => table.Name == key.ReferencedTable.Name)).ToList();
        Assert.Equal(keys, string.Join(' ', links.Select(key => key.Name)));

        // A generator finds the box of a referenced table with this object.
        Assert.All(links, key => Assert.Contains(key.ReferencedTable, schema.Tables));
        Assert.All(schema.Tables, table => Assert.Same(Tables[table.Name].Columns[0], Assert.Single(table.Columns)));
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
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", tables.Take(1).ToList(), [], [], []),
            Factory.CreateSchema(null, "sales", tables.Skip(1).ToList(), [], [], [])]);
        Assert.Equal(expected, await CreateService().IsLargeAsync(structure));
    }

    [Fact]
    public void OriginalStructureIsNotChanged()
    {
        CreateService().GetContent(Structure, CreateService().Start(Tables["Customer"]), ColumnDisplayEnum.All, Favorites);
        Assert.Equal(["Invoice", "Product"], Tables["InvoiceLine"].ForeignKeys.Select(key => key.ReferencedTable.Name));
        Assert.Same(Tables["Customer"], Assert.Single(Tables["Invoice"].ForeignKeys).ReferencedTable);
    }

    // Table ids follow the order of the entire structure.
    private static string InvoiceLine { get; set; } = "table1";
    private static string Invoice { get; set; } = "table2";
    private static string Customer { get; set; } = "table3";
    private static string Country { get; set; } = "table4";

    [Fact]
    public void TableAddsItsNeighborsThenRemovesThem()
    {
        var start = CreateService().Start(Tables["Country"]);
        Assert.Equal("Customer Country", GetNames(start));

        var expanded = Toggle(start, Customer);
        Assert.Equal("Invoice Customer Country", GetNames(expanded));
        Assert.Equal("Customer Country", GetNames(start));
        Assert.Equal("Customer Country", GetNames(Toggle(expanded, Customer)));

        // The start table folds too, with everything that it brought.
        Assert.Equal("Country", GetNames(Toggle(expanded, Country)));
        Assert.Equal("Customer Country", GetNames(Toggle(Toggle(expanded, Country), Country)));
    }

    [Fact]
    public void FoldedTableKeepsTheTablesBroughtByAnother()
    {
        // Customer and InvoiceLine are both neighbors of Invoice.
        var exploration = Toggle(CreateService().Start(Tables["Invoice"]), InvoiceLine);
        Assert.Equal("InvoiceLine Invoice Customer Product", GetNames(exploration));

        // InvoiceLine disappears with its own neighbors, even though it also brings Invoice.
        exploration = Toggle(exploration, Invoice);
        Assert.Equal("Invoice", GetNames(exploration));
        Assert.Empty(exploration.ExpandedTables);

        // Invoice still brings Customer, so folding Customer only removes Country.
        exploration = Toggle(CreateService().Start(Tables["Invoice"]), Customer);
        Assert.Equal("InvoiceLine Invoice Customer Country", GetNames(exploration));
        Assert.Equal("InvoiceLine Invoice Customer", GetNames(Toggle(exploration, Customer)));
    }

    [Fact]
    public void OnlyTablesWithAnEffectAreExplorable()
    {
        var exploration = CreateService().Start(Tables["Invoice"]);
        var content = CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites);
        Assert.Equal([InvoiceLine, Invoice, Customer], content.ExplorableTables.Order());
        Assert.Equal("table2", content.TableIds.Single(item => item.Key.Name == "Invoice").Value);

        // Country is hidden and the last one does not exist. A table without other neighbor has nothing to add or to fold.
        Assert.All(new[] { Country, "table99" }, id => Assert.Null(CreateService().Toggle(Structure, exploration, id)));
        Assert.Contains(Customer, CreateService().GetContent(Structure, Toggle(exploration, Customer), ColumnDisplayEnum.All, Favorites).ExplorableTables);
        Assert.All(new[] { "Employee", "Log" }, name =>
            Assert.Empty(CreateService().GetContent(Structure, CreateService().Start(Tables[name]), ColumnDisplayEnum.All, Favorites).ExplorableTables));
        exploration = CreateService().Start([Tables["Country"], Tables["Customer"]]);
        Assert.Equal([Customer], CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites).ExplorableTables);
    }

    [Fact]
    public void EntireDatabaseIsNotExplorable()
    {
        var content = CreateService().GetContent(Structure, null, ColumnDisplayEnum.All, Favorites);
        Assert.Same(Structure, content.Structure);
        Assert.Equal(9, content.TableIds.Values.Distinct().Count());
        Assert.Empty(content.ExplorableTables);
    }

    [Fact]
    public void ExplorationContinuesAfterAnAnalysisWithoutTheMissingTables()
    {
        var exploration = Toggle(Toggle(CreateService().Start(Tables["Country"]), Customer), Invoice);
        Assert.Equal("InvoiceLine Invoice Customer Country", GetNames(exploration));

        // The new analysis creates other objects, and Invoice no longer exists.
        var country = Factory.CreateTable("dbo", "Country", [], null, []);
        var customer = Factory.CreateTable("dbo", "Customer", [], null, [Factory.CreateForeignKey("key", country, [])]);
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [country, customer], [], [], [])]);
        var renewed = CreateService().Renew(structure, exploration);

        Assert.NotNull(renewed);
        Assert.Same(country, Assert.Single(renewed.StartTables));
        Assert.Equal([country, customer], renewed.ExpandedTables);
        Assert.Null(CreateService().Renew(Factory.CreateDatabaseStructure([]), exploration));
    }

    [Fact]
    public void ChosenTablesAreShownWithoutTheirNeighborsThenExplored()
    {
        var exploration = CreateService().Start([Tables["Invoice"], Tables["Customer"], Tables["Log"]]);
        var schema = Assert.Single(CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites).Structure.Schemas);
        Assert.Equal("Invoice Customer Log", GetNames(exploration));
        Assert.Equal("Invoice-Customer", Assert.Single(schema.Tables.SelectMany(table => table.ForeignKeys), key => schema.Tables.Contains(key.ReferencedTable)).Name);

        exploration = Toggle(exploration, Customer);
        Assert.Equal("Invoice Customer Country Log", GetNames(exploration));
        Assert.Equal("Invoice Customer Log", GetNames(Toggle(exploration, Customer)));

        // The other tables stay when one of them no longer exists.
        var log = Factory.CreateTable("dbo", "Log", [], null, []);
        var renewed = CreateService().Renew(Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [log], [], [], [])]), exploration);
        Assert.Same(log, Assert.Single(renewed!.StartTables));
    }

    [Fact]
    public void KeptTablesStayInAdditionToTheExploredOnes()
    {
        var service = CreateService();
        IList<ITable> start = [Tables["Log"]];
        var exploration = service.ChangeTables(Structure, service.Start(start), start, [Tables["Customer"], Tables["Invoice"]])!;

        // The neighbors of a kept table appear only after a click.
        var before = GetNames(exploration);
        Assert.Equal(["Customer", "Invoice", "Log"], before.Split(' ').Order());
        exploration = Toggle(exploration, Customer);
        Assert.Contains("Country", GetNames(exploration));
        Assert.Equal(2, exploration.KeptTables.Count);

        // A removed table stays when the exploration still brings it. Otherwise, what it added leaves with it.
        Assert.Contains("Invoice", GetNames(service.ChangeTables(Structure, exploration, start, [Tables["Customer"]])!));
        exploration = service.ChangeTables(Structure, exploration, start, [Tables["Invoice"]])!;
        Assert.Equal(["Invoice", "Log"], GetNames(exploration).Split(' ').Order());
        Assert.Empty(exploration.ExpandedTables);

        // The kept tables are enough, even after an analysis.
        exploration = service.ChangeTables(Structure, exploration, [], [Tables["Invoice"]])!;
        Assert.Equal("Invoice", GetNames(service.Renew(Structure, exploration)!));
        Assert.Null(service.ChangeTables(Structure, exploration, [], []));
        Assert.Null(service.Renew(Factory.CreateDatabaseStructure([]), exploration));
    }

    [Fact]
    public void TablesOfAViewAreFoundThroughTheOtherViews()
    {
        IView Create(string name, string[] tables, params IView[] views)
        {
            var view = Factory.CreateView("dbo", name, [], null);
            view.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, [], []);
            return view;
        }
        string? Find(IView view) => CreateService().FindTables(view) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var customers = Create("Customers", ["Customer", "Country"]);
        var invoices = Create("Invoices", ["Invoice", "Customer"], customers);
        var sales = Create("Sales", ["Invoice", "Product"], invoices, customers);
        Assert.Equal("Customer Country", Find(customers));
        Assert.Equal("Invoice Product Customer Country", Find(sales));
        Assert.Equal("", Find(Create("Constant", [])));

        // Views that use each other, and a view that uses itself.
        customers.Dependencies!.Views.Add(sales);
        sales.Dependencies!.Views.Add(sales);
        Assert.Equal("Customer Country Invoice Product", Find(customers));

        // An incomplete list would be misleading.
        customers.Dependencies.Views.Add(Factory.CreateView("dbo", "Unknown", [], null));
        Assert.Null(Find(sales));
    }

    [Fact]
    public void TablesOfAProcedureAreFoundThroughItsViewsAndTheProceduresItCalls()
    {
        IStoredProcedure Create(string name, string[] tables, IList<IView> views, params IStoredProcedure[] procedures)
        {
            var procedure = Factory.CreateStoredProcedure("dbo", name, [], null);
            procedure.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, procedures, []);
            return procedure;
        }
        string? Find(IStoredProcedure procedure) =>
            CreateService().FindTables(procedure) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"], Tables["Country"]], [], [], []);
        var addLog = Create("AddLog", ["Log"], []);
        var addInvoice = Create("AddInvoice", ["Invoice"], [customers], addLog);
        var import = Create("Import", [], [], addInvoice);
        Assert.Equal("Invoice Customer Country Log", Find(addInvoice));
        Assert.Equal("Invoice Customer Country Log", Find(import));

        // A procedure that calls its caller, and one that calls itself.
        addLog.Dependencies!.StoredProcedures.Add(import);
        addLog.Dependencies.StoredProcedures.Add(addLog);
        Assert.Equal("Log Invoice Customer Country", Find(addLog));

        addLog.Dependencies.StoredProcedures.Add(Factory.CreateStoredProcedure("dbo", "Unknown", [], null));
        Assert.Null(Find(import));
    }

    [Fact]
    public void UsersOfATableAreFoundByTheShortestWay()
    {
        var structure = Factory.CreateDatabaseStructure([Factory.CreateSchema(null, "dbo", [], [], [], [])]);
        var schema = structure.Schemas[0];
        string? Find(string table) => CreateService().FindUsers(structure).TryGetValue(Tables[table], out var users)
            ? string.Join(", ", users.Select(user => user.Through is null ? user.Source.Name : $"{user.Source.Name} through {user.Through.Name}"))
            : null;

        var getCountry = Factory.CreateFunction("dbo", "GetCountry", null);
        getCountry.Dependencies = Factory.CreateDependencies([Tables["Country"]], [], [], []);
        schema.Functions.Add(getCountry);
        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [], [], [getCountry]);
        schema.Views.Add(customers);
        var import = Factory.CreateStoredProcedure("dbo", "Import", [], null);
        import.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [customers], [], []);
        schema.StoredProcedures.Add(import);

        // A direct use wins over a use through another object, which is the one named by the source.
        Assert.Equal("Customers, Import", Find("Customer"));
        Assert.Equal("Customers through GetCountry, Import through Customers, GetCountry", Find("Country"));
        Assert.Null(Find("Product"));

        // The shortest way is kept, even when it is found in the last list.
        import.Dependencies.Functions.Add(getCountry);
        Assert.Equal("Customers through GetCountry, Import through GetCountry, GetCountry", Find("Country"));

        // Objects that use each other, then an object whose tables are not known.
        getCountry.Dependencies.Views.Add(customers);
        Assert.Equal("Customers, Import, GetCountry through Customers", Find("Customer"));
        var old = Factory.CreateView("dbo", "Old", [], null);
        schema.Views.Add(old);
        customers.Dependencies.Views.Add(old);
        Assert.Equal("Customers, Import, GetCountry through Customers", Find("Customer"));
    }

    [Fact]
    public void TablesAreFoundThroughTheFunctions()
    {
        IFunction Create(string name, string[] tables, IList<IView> views, params IFunction[] functions)
        {
            var function = Factory.CreateFunction("dbo", name, null);
            function.Dependencies = Factory.CreateDependencies([.. tables.Select(table => Tables[table])], views, [], functions);
            return function;
        }
        string? Find(IDependentObject source) =>
            CreateService().FindTables(source) is { } tables ? string.Join(' ', tables.Select(table => table.Name)) : null;

        var getCountry = Create("GetCountry", ["Country"], []);
        var customers = Factory.CreateView("dbo", "Customers", [], null);
        customers.Dependencies = Factory.CreateDependencies([Tables["Customer"]], [], [], [getCountry]);
        var getInvoices = Create("GetInvoices", ["Invoice"], [customers]);
        var import = Factory.CreateStoredProcedure("dbo", "Import", [], null);
        import.Dependencies = Factory.CreateDependencies([Tables["Log"]], [], [], [getInvoices]);
        Assert.Equal("Customer Country", Find(customers));
        Assert.Equal("Invoice Customer Country", Find(getInvoices));
        Assert.Equal("Log Invoice Customer Country", Find(import));
        Assert.Equal("", Find(Create("Twice", [], [])));

        // A function that uses its caller, and one that uses itself.
        getCountry.Dependencies!.Functions.Add(getInvoices);
        getCountry.Dependencies.Functions.Add(getCountry);
        Assert.Equal("Country Invoice Customer", Find(getCountry));

        getCountry.Dependencies.Functions.Add(Factory.CreateFunction("dbo", "Unknown", null));
        Assert.Null(Find(import));
    }

    private IExploration Toggle(IExploration exploration, string tableId)
    {
        var result = CreateService().Toggle(Structure, exploration, tableId);
        Assert.NotNull(result);
        return result;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ColumnsCanBeHiddenWithoutLosingALink(bool isExplored)
    {
        var exploration = isExplored ? CreateService().Start(Tables["Customer"]) : null;
        var shown = CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites);
        var hidden = CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.None, Favorites);
        static IList<ITable> GetTables(IDiagramContent content) => content.Structure.Schemas.SelectMany(schema => schema.Tables).ToList();
        static IEnumerable<string> GetLinks(IDiagramContent content) => GetTables(content)
            .SelectMany(table => table.ForeignKeys.Where(key => content.TableIds.ContainsKey(key.ReferencedTable)),
                (table, key) => $"{content.TableIds[table]} {content.TableIds[key.ReferencedTable]} {key.ColumnPairs.Count}");

        Assert.NotEmpty(GetLinks(hidden));
        Assert.Equal(GetLinks(shown), GetLinks(hidden));
        Assert.Equal(shown.ExplorableTables, hidden.ExplorableTables);
        Assert.All(GetTables(hidden), table => Assert.Empty(table.Columns));

        // The analyzed structure keeps its columns.
        Assert.Contains(Tables.Values, table => table.Columns.Count > 0);
    }

    // Line has a primary key of two columns, one is also a foreign key. Its Code references a unique column of Product.
    [Theory]
    [InlineData(null, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:")]
    [InlineData("Order", "Order: Id, CustomerId | Line: OrderId, Number, Code | Customer: Id")]
    [InlineData("Product", "Line: OrderId, Number, Code | Product: Id, Code")]
    [InlineData("Customer", "Order: Id, CustomerId | Customer: Id")]
    [InlineData("Note", "Note:")]
    public void OnlyKeysAndLinkedColumnsAreShown(string? start, string expected)
    {
        var structure = CreateKeys();
        var tables = structure.Schemas.Single().Tables;
        var exploration = start is null ? null : CreateService().Start(tables.Single(table => table.Name == start));
        var shown = CreateService().GetContent(structure, exploration, ColumnDisplayEnum.Keys, Favorites);
        Assert.Equal(expected, GetColumns(shown));
        Assert.Empty(shown.ColumnMarks);
    }

    [Theory]
    [InlineData(ColumnDisplayEnum.All, "Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Name, Code | Customer: Id, Name | Note: Text",
        "Date Price* Name Code Name* Text")]
    [InlineData(ColumnDisplayEnum.KeysAndFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:",
        "Price* Code Name*")]
    [InlineData(ColumnDisplayEnum.Keys, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", "")]
    [InlineData(ColumnDisplayEnum.None, "Order: | Line: | Product: | Customer: | Note:", "")]
    public void FavoritesAreShownWithTheKeysAndCanBeMarked(ColumnDisplayEnum columns, string expected, string marks)
    {
        // A key, a column of another schema and a column that disappeared change nothing.
        Favorites = new HashSet<(string, string, string)> { ("dbo", "Line", "Price"), ("dbo", "Customer", "Name"), ("dbo", "Order", "Id"),
            ("old", "Order", "Date"), ("dbo", "Order", "Removed") };
        var content = CreateService().GetContent(CreateKeys(), null, columns, Favorites);
        Assert.Equal(expected, GetColumns(content));

        var names = content.ColumnIds.ToDictionary(item => item.Value, item => item.Key.Name);
        Assert.Equal(marks, string.Join(' ', content.ColumnMarks.SelectMany(kind => kind.Value).Select(item => names[item.Key] + (item.Value ? "*" : ""))));
    }

    [Theory]
    [InlineData(ColumnDisplayEnum.All, "Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Name, Code | Customer: Id, Name | Note: Text", "2.3* 3.2 3.3")]
    [InlineData(ColumnDisplayEnum.KeysAndFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", "3.3")]
    [InlineData(ColumnDisplayEnum.KeysAndAllFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:", "2.3* 3.3")]
    [InlineData(ColumnDisplayEnum.Keys, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", "")]
    public void FavoritesOfThePerspectiveConcernOnlyItsTables(ColumnDisplayEnum columns, string expected, string marks)
    {
        // Note is favorite, but it left the perspective.
        Favorites = new HashSet<(string, string, string)> { ("dbo", "Customer", "Name") };
        var favorites = new HashSet<(string, string, string)> { ("dbo", "Line", "Price"), ("dbo", "Note", "Text") };
        var content = CreateService().GetContent(CreateKeys(), null, columns, Favorites, ([("dbo", "Line"), ("dbo", "Product"), ("dbo", "Gone")], favorites));
        Assert.Equal(expected, GetColumns(content));
        Assert.Equal(marks, content.ColumnMarks.TryGetValue(ColumnMarkEnum.PerspectiveFavorite, out var ids)
            ? string.Join(' ', ids.Select(item => item.Key[5..] + (item.Value ? "*" : ""))) : "");

        // Unreadable favorites have no mark.
        Assert.DoesNotContain(ColumnMarkEnum.Favorite, CreateService().GetContent(CreateKeys(), null, columns, null).ColumnMarks.Keys);
    }

    [Fact]
    public void UsedColumnsAreShownWithTheKeysEvenThroughOtherObjects()
    {
        var structure = CreateKeys();
        var tables = structure.Schemas.Single().Tables.ToDictionary(table => table.Name);
        IView Create(params (string Table, string[]? Columns)[] used)
        {
            var view = Factory.CreateView("dbo", "View", [], null);
            view.Dependencies = Factory.CreateDependencies(used.Select(item => tables[item.Table]).ToList(), [], [], []);
            foreach (var (name, columns) in used)
                view.Dependencies.UsedColumns.Add(tables[name], columns is null ? null : tables[name].Columns.Where(column => columns.Contains(column.Name)).ToList());
            return view;
        }
        string Show(IDependentObject? source) => GetColumns(CreateService().GetContent(structure, null, ColumnDisplayEnum.KeysAndUsedColumns, Favorites, null, source));

        // Only the keys for the tables that the view does not use. A view that is only counted uses no column.
        var other = Create(("Order", []), ("Customer", ["Name"]));
        var view = Create(("Order", ["Date"]), ("Line", ["OrderId"]));
        Assert.Equal("Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(other));
        view.Dependencies!.Views.Add(other);
        other.Dependencies!.Views.Add(view);
        Assert.Equal("Order: Id, Date, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(view));

        // A list that is not complete never hides a column, even when another object gives its own list.
        other.Dependencies.UsedColumns[tables["Order"]] = null;
        view.Dependencies.UsedColumns.Remove(tables["Line"]);
        Assert.Equal("Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(view));
        var found = CreateService().FindUsedColumns(view);
        Assert.Equal((true, false), (found[tables["Order"]] is null, found.ContainsKey(tables["Line"])));
        Assert.Equal("Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", Show(null));
    }

    [Fact]
    public void ColumnKeepsItsIdInAllTheContents()
    {
        var structure = CreateKeys();
        var line = structure.Schemas.Single().Tables[1];
        foreach (var columns in Enum.GetValues<ColumnDisplayEnum>())
            Assert.Equal("table2.4", CreateService().GetContent(structure, CreateService().Start(line), columns, Favorites).ColumnIds[line.Columns[3]]);
    }

    private static string GetColumns(IDiagramContent content) => string.Join(" | ", content.Structure.Schemas.Single().Tables
        .Select(table => $"{table.Name}: {string.Join(", ", table.Columns.Select(column => column.Name))}".Trim()));

    private IDatabaseStructure CreateKeys()
    {
        ITable Create(string name, int keyCount, params string[] columns)
        {
            var created = columns.Select(column => Factory.CreateColumn(column, "int", false)).ToList();
            return Factory.CreateTable("dbo", name, created, keyCount == 0 ? null : Factory.CreatePrimaryKey(null, created.Take(keyCount).ToList()), []);
        }

        void Link(ITable source, int sourceColumn, ITable target, int targetColumn) => source.ForeignKeys.Add(
            Factory.CreateForeignKey("key", target, [(source.Columns[sourceColumn], target.Columns[targetColumn])]));

        var order = Create("Order", 1, "Id", "Date", "CustomerId");
        var line = Create("Line", 2, "OrderId", "Number", "Price", "Code");
        var product = Create("Product", 1, "Id", "Name", "Code");
        var customer = Create("Customer", 1, "Id", "Name");
        var note = Create("Note", 0, "Text");
        Link(order, 2, customer, 0);
        Link(line, 0, order, 0);
        Link(line, 3, product, 2);
        return Factory.CreateDatabaseStructure([Factory.CreateSchema(1, "dbo", [order, line, product, customer, note], [], [], [])]);
    }

    [Theory]
    [InlineData(null, ColumnDisplayEnum.All)]
    [InlineData("Keys", ColumnDisplayEnum.Keys)]
    [InlineData("None", ColumnDisplayEnum.None)]
    [InlineData("7", ColumnDisplayEnum.All)]
    public async Task DefaultColumnsComeFromTheSettings(string? value, ColumnDisplayEnum expected)
    {
        if (value is not null)
            Settings.Values["ColumnDisplay"] = value;
        Assert.Equal(expected, await CreateService().GetDefaultColumnDisplayAsync());
    }

    private string GetNames(IExploration exploration) => string.Join(' ', CreateService().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites)
        .Structure.Schemas.SelectMany(schema => schema.Tables).Select(table => table.Name));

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

    private DatabaseExplorationService CreateService() => new(Repository, Factory, Settings);

    private class RepositoryStub : IDatabaseRepository
    {
        public IDatabaseStructure? Structure { get; set; }

        public Task<IDatabaseStructure?> GetStructureAsync(int databaseId) => Task.FromResult(Structure);

        public Task<IList<IDatabase>> GetAllAsync() => throw new NotSupportedException();
        public Task<IDictionary<int, int>> GetTableCountsAsync() => throw new NotSupportedException();
        public Task<bool> AddAsync(IDatabase database) => throw new NotSupportedException();
        public Task<bool> UpdateAsync(IDatabase database, string name, IConnectionSettings connectionSettings) => throw new NotSupportedException();
        public Task DeleteAsync(IDatabase database) => throw new NotSupportedException();
        public Task SaveOpeningAsync(IDatabase database, DateTimeOffset openedAt) => throw new NotSupportedException();
        public Task SaveStructureAsync(IDatabase database, IDatabaseStructure structure, DateTimeOffset analyzedAt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}

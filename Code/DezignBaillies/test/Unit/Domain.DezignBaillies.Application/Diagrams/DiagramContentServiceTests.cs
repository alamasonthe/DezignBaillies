using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramContentServiceTests
{
    private EntityFactory Factory { get; set; } = new();
    private InvoiceSample Sample { get; set; } = new();
    private IDictionary<string, ITable> Tables => Sample.Tables;
    private IDatabaseStructure Structure => Sample.Structure;
    private ISet<(string SchemaName, string TableName, string ColumnName)> Favorites { get; set; } = new HashSet<(string SchemaName, string TableName, string ColumnName)>();

    [Theory]
    [InlineData("Invoice", "InvoiceLine Invoice Customer", "InvoiceLine-Invoice Invoice-Customer")]
    [InlineData("Employee", "Employee", "Employee-Employee")]
    [InlineData("Left", "Left Right", "Left-Right Right-Left")]
    [InlineData("Log", "Log", "")]
    public void TableIsShownWithItsDirectNeighborsInBothDirections(string start, string tables, string keys)
    {
        var result = CreateContents().GetContent(Structure, CreateService().Start(Tables[start]), ColumnDisplayEnum.All, Favorites).Structure;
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

    [Fact]
    public void OriginalStructureIsNotChanged()
    {
        CreateContents().GetContent(Structure, CreateService().Start(Tables["Customer"]), ColumnDisplayEnum.All, Favorites);
        Assert.Equal(["Invoice", "Product"], Tables["InvoiceLine"].ForeignKeys.Select(key => key.ReferencedTable.Name));
        Assert.Same(Tables["Customer"], Assert.Single(Tables["Invoice"].ForeignKeys).ReferencedTable);
    }

    [Fact]
    public void EntireDatabaseIsNotExplorable()
    {
        var content = CreateContents().GetContent(Structure, null, ColumnDisplayEnum.All, Favorites);
        Assert.Same(Structure, content.Structure);
        Assert.Equal(9, content.TableIds.Values.Distinct().Count());
        Assert.Empty(content.ExplorableTables);
    }

    [Fact]
    public void ExploredTablesKeepTheirIdsAndTheirLinks()
    {
        var content = CreateContents().GetContent(Structure, CreateService().Start(Tables["Invoice"]), ColumnDisplayEnum.All, Favorites);
        Assert.Equal(["table1", "table2", "table3"], content.ExplorableTables.Order());
        Assert.Equal("table2", content.TableIds.Single(item => item.Key.Name == "Invoice").Value);

        // Tables chosen without their neighbors.
        content = CreateContents().GetContent(Structure, CreateService().Start([Tables["Invoice"], Tables["Customer"], Tables["Log"]]), ColumnDisplayEnum.All, Favorites);
        var schema = Assert.Single(content.Structure.Schemas);
        Assert.Equal("Invoice Customer Log", string.Join(' ', schema.Tables.Select(table => table.Name)));
        Assert.Equal("Invoice-Customer", Assert.Single(schema.Tables.SelectMany(table => table.ForeignKeys), key => schema.Tables.Contains(key.ReferencedTable)).Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ColumnsCanBeHiddenWithoutLosingALink(bool isExplored)
    {
        var exploration = isExplored ? CreateService().Start(Tables["Customer"]) : null;
        var shown = CreateContents().GetContent(Structure, exploration, ColumnDisplayEnum.All, Favorites);
        var hidden = CreateContents().GetContent(Structure, exploration, ColumnDisplayEnum.None, Favorites);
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
        var shown = CreateContents().GetContent(structure, exploration, ColumnDisplayEnum.Keys, Favorites);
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
        var content = CreateContents().GetContent(CreateKeys(), null, columns, Favorites);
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
        var content = CreateContents().GetContent(CreateKeys(), null, columns, Favorites, ([("dbo", "Line"), ("dbo", "Product"), ("dbo", "Gone")], favorites));
        Assert.Equal(expected, GetColumns(content));
        Assert.Equal(marks, content.ColumnMarks.TryGetValue(ColumnMarkEnum.PerspectiveFavorite, out var ids)
            ? string.Join(' ', ids.Select(item => item.Key[5..] + (item.Value ? "*" : ""))) : "");

        // Unreadable favorites have no mark.
        Assert.DoesNotContain(ColumnMarkEnum.Favorite, CreateContents().GetContent(CreateKeys(), null, columns, null).ColumnMarks.Keys);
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
        string Show(IDependentObject? source) => GetColumns(CreateContents().GetContent(structure, null, ColumnDisplayEnum.KeysAndUsedColumns, Favorites, null, source));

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
        var found = new ObjectDependencyService().FindUsedColumns(view);
        Assert.Equal((true, false), (found[tables["Order"]] is null, found.ContainsKey(tables["Line"])));
        Assert.Equal("Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", Show(null));
    }

    [Fact]
    public void ColumnKeepsItsIdInAllTheContents()
    {
        var structure = CreateKeys();
        var line = structure.Schemas.Single().Tables[1];
        foreach (var columns in Enum.GetValues<ColumnDisplayEnum>())
            Assert.Equal("table2.4", CreateContents().GetContent(structure, CreateService().Start(line), columns, Favorites).ColumnIds[line.Columns[3]]);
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

    private static DatabaseExplorationService CreateService() => new();

    private DiagramContentService CreateContents() => new(Factory, CreateService(), new ObjectDependencyService());
}

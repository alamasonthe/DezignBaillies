using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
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
    private ISet<(string? SchemaName, string TableName, string ColumnName)> Favorites { get; set; } = new HashSet<(string? SchemaName, string TableName, string ColumnName)>();

    [Theory]
    [InlineData("Invoice", "InvoiceLine Invoice Customer", "InvoiceLine-Invoice Invoice-Customer")]
    [InlineData("Employee", "Employee", "Employee-Employee")]
    [InlineData("Left", "Left Right", "Left-Right Right-Left")]
    [InlineData("Log", "Log", "")]
    public void TableIsShownWithItsDirectNeighborsInBothDirections(string start, string tables, string keys)
    {
        var result = CreateContents().GetContent(Structure, CreateService().Start(Tables[start]), DiagramColumnDisplayEnum.All, Favorites).Structure;
        Assert.All(result.Tables, table => Assert.Equal("dbo", table.SchemaName));
        Assert.Empty(result.Views);
        Assert.Equal(tables, string.Join(' ', result.Tables.Select(table => table.Name)));

        // The other foreign keys stay too, so their columns are marked.
        Assert.All(result.Tables, table => Assert.Equal(Tables[table.Name].ForeignKeys.Count, table.ForeignKeys.Count));
        var links = result.Tables.SelectMany(table => table.ForeignKeys)
            .Where(key => result.Tables.Any(table => table.Name == key.ReferencedTable.Name)).ToList();
        Assert.Equal(keys, string.Join(' ', links.Select(key => key.Name)));

        // A generator finds the box of a referenced table with this object.
        Assert.All(links, key => Assert.Contains(key.ReferencedTable, result.Tables));
        Assert.All(result.Tables, table => Assert.Same(Tables[table.Name].Columns[0], Assert.Single(table.Columns)));
    }

    [Fact]
    public void OriginalStructureIsNotChanged()
    {
        CreateContents().GetContent(Structure, CreateService().Start(Tables["Customer"]), DiagramColumnDisplayEnum.All, Favorites);
        Assert.Equal(["Invoice", "Product"], Tables["InvoiceLine"].ForeignKeys.Select(key => key.ReferencedTable.Name));
        Assert.Same(Tables["Customer"], Assert.Single(Tables["Invoice"].ForeignKeys).ReferencedTable);
    }

    [Fact]
    public void EntireDatabaseIsNotExplorable()
    {
        var content = CreateContents().GetContent(Structure, null, DiagramColumnDisplayEnum.All, Favorites);
        Assert.Same(Structure, content.Structure);
        Assert.Equal(9, content.TableIds.Values.Distinct().Count());
        Assert.Empty(content.ExplorableTables);
    }

    [Fact]
    public void ExploredTablesKeepTheirIdsAndTheirLinks()
    {
        var content = CreateContents().GetContent(Structure, CreateService().Start(Tables["Invoice"]), DiagramColumnDisplayEnum.All, Favorites);
        Assert.Equal(["table1", "table2", "table3"], content.ExplorableTables.Order());
        Assert.Equal("table2", content.TableIds.Single(item => item.Key.Name == "Invoice").Value);

        // Tables chosen without their neighbors.
        content = CreateContents().GetContent(Structure, CreateService().Start([Tables["Invoice"], Tables["Customer"], Tables["Log"]]), DiagramColumnDisplayEnum.All, Favorites);
        var structure = content.Structure;
        Assert.Equal("Invoice Customer Log", string.Join(' ', structure.Tables.Select(table => table.Name)));
        Assert.Equal("Invoice-Customer", Assert.Single(structure.Tables.SelectMany(table => table.ForeignKeys), key => structure.Tables.Contains(key.ReferencedTable)).Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ColumnsCanBeHiddenWithoutLosingALink(bool isExplored)
    {
        var exploration = isExplored ? CreateService().Start(Tables["Customer"]) : null;
        var shown = CreateContents().GetContent(Structure, exploration, DiagramColumnDisplayEnum.All, Favorites);
        var hidden = CreateContents().GetContent(Structure, exploration, DiagramColumnDisplayEnum.None, Favorites);
        static IList<ITable> GetTables(IDiagramContent content) => content.Structure.Tables.ToList();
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
        var tables = structure.Tables;
        var exploration = start is null ? null : CreateService().Start(tables.Single(table => table.Name == start));
        var shown = CreateContents().GetContent(structure, exploration, DiagramColumnDisplayEnum.Keys, Favorites);
        Assert.Equal(expected, GetColumns(shown));
        Assert.Empty(shown.ColumnMarks);
    }

    [Theory]
    [InlineData(DiagramColumnDisplayEnum.All, "Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Name, Code | Customer: Id, Name | Note: Text",
        "Date Price* Name Code Name* Text")]
    [InlineData(DiagramColumnDisplayEnum.KeysAndFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:",
        "Price* Code Name*")]
    [InlineData(DiagramColumnDisplayEnum.Keys, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", "")]
    [InlineData(DiagramColumnDisplayEnum.None, "Order: | Line: | Product: | Customer: | Note:", "")]
    public void FavoritesAreShownWithTheKeysAndCanBeMarked(DiagramColumnDisplayEnum columns, string expected, string marks)
    {
        // A key, a column of another schema and a column that disappeared change nothing.
        Favorites = new HashSet<(string?, string, string)> { ("dbo", "Line", "Price"), ("dbo", "Customer", "Name"), ("dbo", "Order", "Id"),
            ("old", "Order", "Date"), ("dbo", "Order", "Removed") };
        var content = CreateContents().GetContent(CreateKeys(), null, columns, Favorites);
        Assert.Equal(expected, GetColumns(content));

        var names = content.ColumnIds.ToDictionary(item => item.Value, item => item.Key.Name);
        Assert.Equal(marks, string.Join(' ', content.ColumnMarks.SelectMany(kind => kind.Value).Select(item => names[item.Key] + (item.Value ? "*" : ""))));
    }

    [Theory]
    [InlineData(DiagramColumnDisplayEnum.All, "Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Name, Code | Customer: Id, Name | Note: Text", "2.3* 3.2 3.3")]
    [InlineData(DiagramColumnDisplayEnum.KeysAndFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", "3.3")]
    [InlineData(DiagramColumnDisplayEnum.KeysAndAllFavorites, "Order: Id, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:", "2.3* 3.3")]
    [InlineData(DiagramColumnDisplayEnum.Keys, "Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", "")]
    public void FavoritesOfThePerspectiveConcernOnlyItsTables(DiagramColumnDisplayEnum columns, string expected, string marks)
    {
        // Note is favorite, but it left the perspective.
        Favorites = new HashSet<(string?, string, string)> { ("dbo", "Customer", "Name") };
        var favorites = new HashSet<(string?, string, string)> { ("dbo", "Line", "Price"), ("dbo", "Note", "Text") };
        var content = CreateContents().GetContent(CreateKeys(), null, columns, Favorites, ([("dbo", "Line"), ("dbo", "Product"), ("dbo", "Gone")], favorites));
        Assert.Equal(expected, GetColumns(content));
        Assert.Equal(marks, content.ColumnMarks.TryGetValue(DiagramColumnMarkEnum.PerspectiveFavorite, out var ids)
            ? string.Join(' ', ids.Select(item => item.Key[5..] + (item.Value ? "*" : ""))) : "");

        // Unreadable favorites have no mark.
        Assert.DoesNotContain(DiagramColumnMarkEnum.Favorite, CreateContents().GetContent(CreateKeys(), null, columns, null).ColumnMarks.Keys);
    }

    [Fact]
    public void UsedColumnsAreShownWithTheKeysEvenThroughOtherObjects()
    {
        var structure = CreateKeys();
        var tables = structure.Tables.ToDictionary(table => table.Name);
        IView Create(params (string Table, string[]? Columns)[] used)
        {
            var view = Factory.CreateView("dbo", "View", [], null);
            view.Dependencies = Factory.CreateDependencies(used.Select(item => tables[item.Table]).ToList(), [], [], []);
            foreach (var (name, columns) in used)
                view.Dependencies.ColumnUsages.Add(tables[name], columns is null ? null : tables[name].Columns.Where(column => columns.Contains(column.Name)).ToList());
            return view;
        }
        string Show(IDependentObject? source) => GetColumns(CreateContents().GetContent(structure, null, DiagramColumnDisplayEnum.KeysAndUsedColumns, Favorites, null, source));

        // Only the keys for the tables that the view does not use. A view that is only counted uses no column.
        var other = Create(("Order", []), ("Customer", ["Name"]));
        var view = Create(("Order", ["Date"]), ("Line", ["OrderId"]));
        Assert.Equal("Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(other));
        view.Dependencies!.Views.Add(other);
        other.Dependencies!.Views.Add(view);
        Assert.Equal("Order: Id, Date, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(view));

        // A list that is not complete never hides a column, even when another object gives its own list.
        other.Dependencies.ColumnUsages[tables["Order"]] = null;
        view.Dependencies.ColumnUsages.Remove(tables["Line"]);
        Assert.Equal("Order: Id, Date, CustomerId | Line: OrderId, Number, Price, Code | Product: Id, Code | Customer: Id, Name | Note:", Show(view));
        var found = new ObjectDependencyService().FindColumnUsages(view);
        Assert.Equal((true, false), (found[tables["Order"]] is null, found.ContainsKey(tables["Line"])));
        Assert.Equal("Order: Id, CustomerId | Line: OrderId, Number, Code | Product: Id, Code | Customer: Id | Note:", Show(null));
    }

    [Fact]
    public void ColumnKeepsItsIdInAllTheContents()
    {
        var structure = CreateKeys();
        var line = structure.Tables[1];
        foreach (var columns in Enum.GetValues<DiagramColumnDisplayEnum>())
            Assert.Equal("table2.4", CreateContents().GetContent(structure, CreateService().Start(line), columns, Favorites).ColumnIds[line.Columns[3]]);
    }

    private static string GetColumns(IDiagramContent content) => string.Join(" | ", content.Structure.Tables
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
        return Factory.CreateDatabaseStructure([order, line, product, customer, note], [], [], []);
    }

    private static TableExplorationService CreateService() => new();

    private DiagramContentService CreateContents() => new(Factory, CreateService(), new ObjectDependencyService());
}

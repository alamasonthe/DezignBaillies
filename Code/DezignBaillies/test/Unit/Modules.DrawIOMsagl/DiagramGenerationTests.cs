using System.Globalization;
using System.Xml.Linq;
using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using DrawIOMsagl;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramGenerationTests
{
    private IDatabaseStructure Shop { get; set; } = TestStructure.Create(
        "Countries: Id, Name",
        "Customers: Id, Name, CountryId > Countries, FavoriteOrderId > Orders",
        "Employees: Id, ManagerId > Employees",
        "Orders: Id, BillingId > Customers, ShippingId > Customers, EmployeeId > Employees",
        "Lines: Id, OrderId > Orders, ProductId > Products",
        "Products: Id, Name, CountryId > Countries",
        "Logs: Id, Text",
        "Versions: Id");

    /// <summary>One table referenced by many others.</summary>
    private IDatabaseStructure Star { get; set; } = TestStructure.Create(
        ["Products: Id", .. Enumerable.Range(1, 30).Select(index => $"Table{index}: Id, ProductId > Products")]);

    [Fact]
    public async Task EveryTableColumnAndLinkIsWrittenOnce()
    {
        var cells = GetCells(await GenerateAsync(Shop));

        Assert.Equal(cells.Count, cells.Select(cell => Get(cell, "id")).Distinct().Count());
        Assert.Equal(["Countries", "Customers", "Employees", "Orders", "Lines", "Products", "Logs", "Versions"],
            GetTables(cells).Select(cell => Get(cell, "value")));
        Assert.Equal(21, cells.Count(cell => Get(cell, "id").EndsWith(".name")));
        Assert.Equal(9, GetLinks(cells).Count);
        Assert.Contains(cells, cell => Get(cell, "id") == "table2.3.key" && Get(cell, "value") == "FK");
        Assert.Contains(GetLinks(cells), link => Get(link, "source") == "table1.1" && Get(link, "target") == "table2.3");
    }

    [Theory]
    [InlineData("Orthogonal")]
    [InlineData("Straight")]
    [InlineData("Curved")]
    public async Task ArrowGoesFromThePrimaryKeyToTheForeignKey(string linkStyle)
    {
        var structure = TestStructure.Create("Invoices: InvoiceNumber", "InvoiceLines: Id, InvoiceNumber > Invoices, ParentId > InvoiceLines");
        var links = GetLinks(GetCells(await GenerateAsync(structure, $$"""{"LinkStyle":"{{linkStyle}}"}""")));

        Assert.Equal([("table1.1", "table2.2"), ("table2.1", "table2.3")], links.Select(link => (Get(link, "source"), Get(link, "target"))));
        Assert.All(links, link => Assert.Contains("endArrow=classic;", Get(link, "style")));
        Assert.All(links, link => Assert.DoesNotContain("startArrow", Get(link, "style")));
    }

    [Fact]
    public async Task ArrowStartsAtTheReferencedColumnEvenOutsideThePrimaryKey()
    {
        var structure = TestStructure.Create("Countries: Id, Code", "Customers: Id, CountryCode");
        var (countries, customers) = (structure.Schemas[0].Tables[0], structure.Schemas[0].Tables[1]);
        customers.ForeignKeys.Add(new EntityFactory().CreateForeignKey("FK", countries, [(customers.Columns[1], countries.Columns[1])]));

        var link = Assert.Single(GetLinks(GetCells(await GenerateAsync(structure))));
        Assert.Equal(("table1.2", "table2.2"), (Get(link, "source"), Get(link, "target")));
    }

    [Theory]
    [InlineData(40, DiagramLayoutEnum.Horizontal)]
    [InlineData(80, DiagramLayoutEnum.Horizontal)]
    [InlineData(200, DiagramLayoutEnum.Horizontal)]
    [InlineData(40, DiagramLayoutEnum.Vertical)]
    [InlineData(80, DiagramLayoutEnum.Vertical)]
    [InlineData(200, DiagramLayoutEnum.Vertical)]
    public async Task TablesKeepTheirDistanceAndLinksGoAroundThem(int spacing, DiagramLayoutEnum layout)
    {
        var options = new DiagramOptions { Layout = layout };
        var cells = GetCells(await GenerateAsync(Shop, $$"""{"TableSpacing":{{spacing}}}""", options));
        var boxes = GetTables(cells).ToDictionary(cell => Get(cell, "id"), GetBox);

        foreach (var first in boxes)
        {
            foreach (var second in boxes.Where(box => string.CompareOrdinal(box.Key, first.Key) > 0))
                Assert.True(GetDistance(first.Value, second.Value) >= spacing - 1, $"{first.Key} is too close to {second.Key}.");
        }

        foreach (var link in GetLinks(cells))
        {
            var points = GetPath(link, boxes);
            foreach (var (start, end) in points.Zip(points.Skip(1)))
            {
                Assert.True(Math.Abs(start.X - end.X) < 1 || Math.Abs(start.Y - end.Y) < 1, "The segment is not horizontal or vertical.");
                Assert.DoesNotContain(boxes.Values, box => Crosses(start, end, box));
            }
        }
    }

    [Theory]
    [InlineData("{}", "edgeStyle=orthogonalEdgeStyle;rounded=1;jumpStyle=arc;")]
    [InlineData("""{"RoundedCorners":false,"LineJumps":"Gap"}""", "edgeStyle=orthogonalEdgeStyle;rounded=0;jumpStyle=gap;")]
    [InlineData("""{"LinkStyle":"Straight","LineJumps":"Sharp"}""", "edgeStyle=none;rounded=1;jumpStyle=sharp;")]
    [InlineData("""{"LinkStyle":"Curved"}""", "edgeStyle=orthogonalEdgeStyle;curved=1;curveGeometry=1;rounded=1;jumpStyle=arc;")]
    [InlineData("""{"LineJumps":"None"}""", "edgeStyle=orthogonalEdgeStyle;rounded=1;endArrow")]
    public async Task SettingsChangeTheStyleOfTheLinks(string settings, string expected)
    {
        var links = GetLinks(GetCells(await GenerateAsync(Shop, settings)));
        Assert.All(links, link => Assert.StartsWith(expected, Get(link, "style")));
    }

    [Fact]
    public async Task SameStructureGivesTheSameDiagram()
    {
        Assert.Equal(await GenerateAsync(Shop), await GenerateAsync(Shop));
        Assert.Equal(await GenerateAsync(Star), await GenerateAsync(Star));
    }

    [Fact]
    public async Task TableKeepsItsIdWhenTheOthersAreHidden()
    {
        var content = Contents.GetContent(Shop, Exploration.Start(Shop.Schemas[0].Tables[5]), ColumnDisplayEnum.All, new HashSet<(string SchemaName, string TableName, string ColumnName)>());
        var cells = GetCells(await new DiagramGeneration().GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, new DiagramOptions(), "{}"));

        Assert.Equal([("table1", "Countries"), ("table5", "Lines"), ("table6", "Products")],
            GetTables(cells).Select(cell => (Get(cell, "id"), Get(cell, "value"))));
        Assert.Contains(GetLinks(cells), link => Get(link, "source") == "table6.1" && Get(link, "target") == "table5.3");
    }

    [Fact]
    public async Task HorizontalLayoutSpreadsAHighColumnToTheRightOfItsReferencedTable()
    {
        var vertical = GetTables(GetCells(await GenerateAsync(Star, options: new DiagramOptions { Layout = DiagramLayoutEnum.Vertical }))).Select(GetBox).ToList();
        var horizontal = GetTables(GetCells(await GenerateAsync(Star))).Select(GetBox).ToList();

        Assert.Equal(2, vertical.Select(box => Math.Round(box.Left)).Distinct().Count());
        Assert.True(GetRatio(vertical) < 0.3);
        Assert.InRange(GetRatio(horizontal), 1, 3);
        Assert.All(horizontal.Skip(1), box => Assert.True(box.Left > horizontal[0].Right));
    }

    [Fact]
    public async Task HorizontalLayoutKeepsADiagramThatIsAlreadyWide()
    {
        var chain = TestStructure.Create("A: Id", "B: Id, AId > A", "C: Id, BId > B", "D: Id, CId > C");
        Assert.Equal(await GenerateAsync(chain, options: new DiagramOptions { Layout = DiagramLayoutEnum.Vertical }), await GenerateAsync(chain));
    }

    [Theory]
    [InlineData(DiagramLayoutEnum.Horizontal)]
    [InlineData(DiagramLayoutEnum.Vertical)]
    public async Task HiddenTypesMakeTheTablesNarrower(DiagramLayoutEnum layout)
    {
        var shown = GetCells(await GenerateAsync(Shop, options: new DiagramOptions { Layout = layout }));
        var hidden = GetCells(await GenerateAsync(Shop, options: new DiagramOptions { Layout = layout, ShowTypes = false }));

        Assert.Contains(shown, cell => Get(cell, "id").EndsWith(".type"));
        Assert.DoesNotContain(hidden, cell => Get(cell, "id").EndsWith(".type"));
        Assert.Equal(21, hidden.Count(cell => Get(cell, "id").EndsWith(".key")));
        Assert.Equal(GetLinks(shown).Select(link => (Get(link, "source"), Get(link, "target"))),
            GetLinks(hidden).Select(link => (Get(link, "source"), Get(link, "target"))));

        // The cells of a row always fill the table, even under a long title.
        foreach (var (before, after) in GetTables(shown).Zip(GetTables(hidden)))
        {
            Assert.True(GetWidth(after) < GetWidth(before));
            var row = Get(after, "id") + ".1";
            Assert.Equal(GetWidth(after), hidden.Where(cell => Get(cell, "parent") == row).Sum(GetWidth), 3);
        }
    }

    [Theory]
    [InlineData(DiagramLayoutEnum.Horizontal)]
    [InlineData(DiagramLayoutEnum.Vertical)]
    public async Task TablesWithoutColumnsKeepAllTheirLinks(DiagramLayoutEnum layout)
    {
        var options = new DiagramOptions { Layout = layout };
        var shown = GetCells(await GenerateAsync(Shop, options: options));
        var hidden = GetCells(await GenerateAsync(Shop, options: options, columns: ColumnDisplayEnum.None));
        static string GetTable(string id) => id.Split('.')[0];

        // Only the tables and the links remain, with their two technical cells.
        Assert.Equal(2 + 8 + 9, hidden.Count);
        Assert.Equal(GetTables(shown).Select(cell => (Get(cell, "id"), Get(cell, "value"))), GetTables(hidden).Select(cell => (Get(cell, "id"), Get(cell, "value"))));
        Assert.Equal(GetLinks(shown).Select(link => (GetTable(Get(link, "source")), GetTable(Get(link, "target")))),
            GetLinks(hidden).Select(link => (Get(link, "source"), Get(link, "target"))));

        var boxes = GetTables(hidden).ToDictionary(cell => Get(cell, "id"), GetBox);
        Assert.All(boxes.Values, box => Assert.InRange(box.Bottom - box.Top, 30, 50));
        foreach (var link in GetLinks(hidden))
        {
            var points = GetPath(link, boxes);
            foreach (var (start, end) in points.Zip(points.Skip(1)))
            {
                Assert.True(Math.Abs(start.X - end.X) < 1 || Math.Abs(start.Y - end.Y) < 1, "The segment is not horizontal or vertical.");
                Assert.DoesNotContain(boxes.Values, box => Crosses(start, end, box));
            }
        }

        // Each arrow has its own place, even for two links between the same tables or from a table to itself.
        var arrows = GetLinks(hidden).Select(link => GetPath(link, boxes)[^1]).ToList();
        foreach (var (index, arrow) in arrows.Index())
            Assert.All(arrows.Take(index), other => Assert.True(Math.Abs(arrow.X - other.X) + Math.Abs(arrow.Y - other.Y) > 7));
        var self = Assert.Single(GetLinks(hidden), link => Get(link, "source") == Get(link, "target"));
        Assert.True(Math.Abs(GetPath(self, boxes)[0].Y - GetPath(self, boxes)[^1].Y) > 7);
    }

    [Theory]
    [InlineData(ColumnDisplayEnum.All)]
    [InlineData(ColumnDisplayEnum.Keys)]
    public async Task ForeignKeyTowardATableOutsideTheDiagramIsMarkedWithoutLink(ColumnDisplayEnum columns)
    {
        var structure = TestStructure.Create("Customers: Id", "Orders: Id, CustomerId > Customers");
        var content = Contents.GetContent(structure, Exploration.Start([structure.Schemas[0].Tables[1]]), columns, new HashSet<(string SchemaName, string TableName, string ColumnName)>());
        var cells = GetCells(await new DiagramGeneration().GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, new DiagramOptions(), "{}"));
        Assert.Single(GetTables(cells));
        Assert.Equal(["PK", "FK"], cells.Where(cell => Get(cell, "id").EndsWith(".key")).Select(cell => Get(cell, "value")));
        Assert.Empty(GetLinks(cells));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task RowsKeepASpaceForTheMarksWithoutWritingThem(bool showTypes, int markCount)
    {
        async Task<IList<XElement>> GetAsync(int count) => GetCells(await GenerateAsync(Shop,
            options: new DiagramOptions { ShowTypes = showTypes, Marks = Enum.GetValues<ColumnMarkEnum>().Take(count).ToList() }));
        var (with, without) = (await GetAsync(markCount), await GetAsync(0));
        Assert.Equal(without.Select(cell => (Get(cell, "id"), Get(cell, "value"))), with.Select(cell => (Get(cell, "id"), Get(cell, "value"))));
        static double GetWidth(XElement cell) => GetBox(cell).Right - GetBox(cell).Left;
        Assert.All(GetTables(with).Zip(GetTables(without)), pair => Assert.InRange(GetWidth(pair.First) - GetWidth(pair.Second), 0, 24 * markCount));
        Assert.Contains(GetTables(with).Zip(GetTables(without)), pair => GetWidth(pair.First) - GetWidth(pair.Second) == 24 * markCount);
    }

    [Fact]
    public async Task LinksKeepTheirColumnsWhenOnlyTheKeysAreShown()
    {
        var structure = TestStructure.Create("Customers: Id, Name", "Orders: Id, Date, Comment, CustomerId > Customers");
        var cells = GetCells(await GenerateAsync(structure, columns: ColumnDisplayEnum.Keys));
        var names = cells.Where(cell => Get(cell, "id").EndsWith(".name")).ToDictionary(cell => Get(cell, "id"), cell => Get(cell, "value"));
        Assert.Equal(["Id", "Id", "CustomerId"], names.Values);
        var link = Assert.Single(GetLinks(cells));
        Assert.Equal(("Id", "CustomerId"), (names[Get(link, "source") + ".name"], names[Get(link, "target") + ".name"]));
        Assert.Equal([30 + 26, 30 + 2 * 26], GetTables(cells).Select(GetBox).Select(box => box.Bottom - box.Top));
    }

    [Fact]
    public async Task TableWithManyForeignKeysGrowsToSeparateTheirArrows()
    {
        var structure = TestStructure.Create([.. Enumerable.Range(1, 12).Select(index => $"Parent{index}: Id"),
            "Child: Id, " + string.Join(", ", Enumerable.Range(1, 12).Select(index => $"Id{index} > Parent{index}"))]);
        foreach (var style in new[] { "Orthogonal", "Straight" })
        {
            var cells = GetCells(await GenerateAsync(structure, $$"""{"LinkStyle":"{{style}}"}""", columns: ColumnDisplayEnum.None));
            var boxes = GetTables(cells).ToDictionary(cell => Get(cell, "id"), GetBox);
            var heights = GetLinks(cells).Select(link => GetPath(link, boxes)[^1].Y).Order().ToList();
            Assert.All(heights.Zip(heights.Skip(1)), pair => Assert.True(pair.Second - pair.First > 9));
        }
    }

    [Fact]
    public async Task LongTitleWidensTheNamesWhenTypesAreHidden()
    {
        var cells = GetCells(await GenerateAsync(TestStructure.Create("AVeryLongTableNameForOneShortColumn: Id"), options: new DiagramOptions { ShowTypes = false }));
        var table = Assert.Single(GetTables(cells));

        Assert.True(GetWidth(table) > 35 * 7);
        Assert.Equal(GetWidth(table), cells.Where(cell => Get(cell, "parent") == "table1.1").Sum(GetWidth), 3);
    }

    [Fact]
    public async Task CompositeKeyHasOneLink()
    {
        var structure = TestStructure.Create("Parents: A, B", "Children: Id, A, B");
        var (parents, children) = (structure.Schemas[0].Tables[0], structure.Schemas[0].Tables[1]);
        children.ForeignKeys.Add(new EntityFactory().CreateForeignKey("FK", parents,
            [(children.Columns[1], parents.Columns[0]), (children.Columns[2], parents.Columns[1])]));

        var cells = GetCells(await GenerateAsync(structure));

        var link = Assert.Single(GetLinks(cells));
        Assert.Equal(("table1.1", "table2.2"), (Get(link, "source"), Get(link, "target")));
        Assert.Equal(2, cells.Count(cell => Get(cell, "value") == "FK"));
    }

    [Fact]
    public async Task SpecialCharactersAreKept()
    {
        var name = "<b>\"Été\" & 'co'</b> 😀";
        var cells = GetCells(await GenerateAsync(TestStructure.Create($"{name}: Id")));
        Assert.Equal(name, Get(Assert.Single(GetTables(cells)), "value"));

        // XML cannot contain these characters.
        cells = GetCells(await GenerateAsync(TestStructure.Create("A\u0001B\uD800: Id")));
        Assert.Equal("AB\uFFFD", Get(Assert.Single(GetTables(cells)), "value"));
    }

    [Fact]
    public async Task SchemaNameIsShownOnlyWhenThereAreSeveral()
    {
        var factory = new EntityFactory();
        var structure = factory.CreateDatabaseStructure(
            [.. new[] { "main", "archive" }.Select(schema => factory.CreateSchema(null, schema,
                [factory.CreateTable(schema, "Orders", [], null, [])], [], [], []))]);

        Assert.Equal(["main.Orders", "archive.Orders"],
            GetTables(GetCells(await GenerateAsync(structure))).Select(cell => Get(cell, "value")));
    }

    [Fact]
    public async Task ViewsStoredProceduresAndFunctionsDoNotChangeTheDiagram()
    {
        var factory = new EntityFactory();
        var structure = TestStructure.Create("Orders: Id");
        var expected = await GenerateAsync(structure);

        structure.Schemas[0].Views.Add(factory.CreateView("main", "Names", [factory.CreateColumn("Id", "int", false)], "SELECT 1"));
        structure.Schemas.Add(factory.CreateSchema(null, "reports", [], [factory.CreateView("reports", "Totals", [], null)],
            [factory.CreateStoredProcedure("reports", "Refresh", [], null)],
            [factory.CreateFunction("reports", "GetTotal", null)]));

        Assert.Equal(expected, await GenerateAsync(structure));
    }

    [Fact]
    public async Task EmptyStructureGivesAnEmptyDiagram()
    {
        Assert.Equal(2, GetCells(await GenerateAsync(TestStructure.Create())).Count);
        Assert.Equal(2, GetCells(await GenerateAsync(new EntityFactory().CreateDatabaseStructure([]))).Count);
    }

    private static Task<string> GenerateAsync(IDatabaseStructure structure, string settings = "{}", IDiagramOptions? options = null,
        ColumnDisplayEnum columns = ColumnDisplayEnum.All)
    {
        var content = Contents.GetContent(structure, null, columns, new HashSet<(string SchemaName, string TableName, string ColumnName)>());
        return new DiagramGeneration().GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, options ?? new DiagramOptions(), settings);
    }

    private static DatabaseExplorationService Exploration { get; set; } = new();
    private static DiagramContentService Contents { get; set; } = new(new EntityFactory(), Exploration, new ObjectDependencyService());

    #region Reading of the diagram

    private static IList<XElement> GetCells(string diagram) => XDocument.Parse(diagram)
        .Element("mxfile")!.Element("diagram")!.Element("mxGraphModel")!.Element("root")!.Elements("mxCell").ToList();

    private static IList<XElement> GetTables(IList<XElement> cells) =>
        cells.Where(cell => Get(cell, "style").StartsWith("shape=table;")).ToList();

    private static IList<XElement> GetLinks(IList<XElement> cells) => cells.Where(cell => Get(cell, "edge") == "1").ToList();

    private static string Get(XElement cell, string attribute) => cell.Attribute(attribute)?.Value ?? "";

    private static (double Left, double Top, double Right, double Bottom) GetBox(XElement cell)
    {
        var geometry = cell.Element("mxGeometry")!;
        double Read(string name) => (double)geometry.Attribute(name)!;
        return (Read("x"), Read("y"), Read("x") + Read("width"), Read("y") + Read("height"));
    }

    private static double GetWidth(XElement cell) => (double)cell.Element("mxGeometry")!.Attribute("width")!;

    private static double GetRatio(IList<(double Left, double Top, double Right, double Bottom)> boxes) =>
        (boxes.Max(box => box.Right) - boxes.Min(box => box.Left)) / (boxes.Max(box => box.Bottom) - boxes.Min(box => box.Top));

    private static double GetDistance((double Left, double Top, double Right, double Bottom) first,
        (double Left, double Top, double Right, double Bottom) second)
    {
        var horizontal = Math.Max(first.Left - second.Right, second.Left - first.Right);
        var vertical = Math.Max(first.Top - second.Bottom, second.Top - first.Bottom);
        return Math.Max(horizontal, vertical);
    }

    private static IList<(double X, double Y)> GetPath(XElement link,
        IDictionary<string, (double Left, double Top, double Right, double Bottom)> boxes)
    {
        (double X, double Y) GetEnd(string attribute, string rightStyle, string heightStyle)
        {
            var id = Get(link, attribute).Split('.');
            var box = boxes[id[0]];
            var style = Get(link, "style");
            var height = double.Parse(style.Split(';').Single(item => item.StartsWith(heightStyle))[heightStyle.Length..], CultureInfo.InvariantCulture);
            return (style.Contains(rightStyle) ? box.Right : box.Left,
                id.Length == 1 ? box.Top + (box.Bottom - box.Top) * height : box.Top + 30 + (int.Parse(id[1]) - 0.5) * 26);
        }

        var bends = link.Descendants("mxPoint").Select(point => ((double)point.Attribute("x")!, (double)point.Attribute("y")!));
        return [GetEnd("source", "exitX=1", "exitY="), .. bends, GetEnd("target", "entryX=1", "entryY=")];
    }

    private static bool Crosses((double X, double Y) start, (double X, double Y) end,
        (double Left, double Top, double Right, double Bottom) box) =>
        Math.Max(start.X, end.X) > box.Left + 1 && Math.Min(start.X, end.X) < box.Right - 1
        && Math.Max(start.Y, end.Y) > box.Top + 1 && Math.Min(start.Y, end.Y) < box.Bottom - 1;

    #endregion
}

using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Contracts.Diagrams;
using DezignBaillies.Contracts.Structure;
using Mermaid;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramGenerationTests
{
    private EntityFactory Factory { get; set; } = new();

    [Fact]
    public async Task CompositeForeignKeyProducesOneIdentifyingRelationship()
    {
        var a = Factory.CreateColumn("A", "int", false);
        var b = Factory.CreateColumn("B", "int", false);
        var parent = Factory.CreateTable("sales", "Orders", [a, b], Factory.CreatePrimaryKey(null, [a, b]), []);
        var x = Factory.CreateColumn("X", "int", false);
        var y = Factory.CreateColumn("Y", "int", false);
        var key = Factory.CreateForeignKey("FK_Order", parent, [(x, a), (y, b)]);
        var child = Factory.CreateTable("sales", "Details", [x, y], Factory.CreatePrimaryKey(null, [x, y]), [key]);

        var result = await GenerateAsync([parent, child]);

        Assert.Contains("int X PK, FK", result);
        Assert.Contains("int Y PK, FK", result);
        Assert.Single(result.Split('\n'), line => line.Contains("table1 ||--o| table2 : \"FK_Order\""));
    }

    [Fact]
    public async Task NullableSelfReferenceAndExternalKeyKeepTheirColumnMarks()
    {
        var id = Factory.CreateColumn("Id", "int", false);
        var manager = Factory.CreateColumn("ManagerId", "int", true);
        var site = Factory.CreateColumn("SiteId", "int", false);
        var staff = Factory.CreateTable("hr", "Staff", [id, manager, site], Factory.CreatePrimaryKey(null, [id]), []);
        var externalId = Factory.CreateColumn("Id", "int", false);
        var external = Factory.CreateTable("hr", "Sites", [externalId], null, []);
        staff.ForeignKeys.Add(Factory.CreateForeignKey("Manager", staff, [(manager, id)]));
        staff.ForeignKeys.Add(Factory.CreateForeignKey("Site", external, [(site, externalId)]));

        var result = await GenerateAsync([staff]);

        Assert.Contains("table1 |o..o{ table1 : \"Manager\"", result);
        Assert.Contains("int SiteId FK", result);
        Assert.DoesNotContain("Sites", result);
        Assert.Single(result.Split('\n'), line => line.Contains(" : "));
    }

    [Fact]
    public async Task HandlesDuplicateTableNamesAndCollidingColumnTokens()
    {
        var a = Factory.CreateColumn("Unit price", "decimal(10,2)", true);
        var b = Factory.CreateColumn("Unit_price", "int", false);
        var first = Factory.CreateTable("sales", "Items", [a, b], null, []);
        first.UniqueConstraints.Add(Factory.CreateUniqueConstraint("UniquePrice", [b]));
        var second = Factory.CreateTable("archive", "Items", [], null, []);

        var result = await GenerateAsync([first, second]);

        Assert.Contains("table1[\"sales.Items\"]", result);
        Assert.Contains("table2[\"archive.Items\"]", result);
        Assert.Contains("Unit_price \"Unit price / decimal(10,2)\"", result);
        Assert.Contains("Unit_price_2 UK", result);
    }

    [Fact]
    public async Task HidesTypesAndKeepsQuotedNamesOnOneLine()
    {
        var column = Factory.CreateColumn("First name", "nvarchar(50)", false);
        var table = Factory.CreateTable("hr", "A\"\nB", [column], null, []);
        var result = await GenerateAsync([table], new DiagramOptions { Layout = DiagramLayoutEnum.Vertical, ShowTypes = false });

        Assert.Contains("direction TB", result);
        Assert.Contains("table1[\"A#34; B\"]", result);
        Assert.DoesNotContain("nvarchar", result);
        Assert.Contains("column First_name", result);
    }

    private Task<string> GenerateAsync(IList<ITable> tables, DiagramOptions? options = null)
    {
        var schemas = tables.GroupBy(table => table.SchemaName)
            .Select(group => Factory.CreateSchema(null, group.Key, group.ToList(), [], [], [])).ToList();
        var ids = tables.Index().ToDictionary(pair => pair.Item, pair => $"table{pair.Index + 1}");
        var columns = tables.SelectMany(table => table.Columns).Index()
            .ToDictionary(pair => pair.Item, pair => $"column{pair.Index + 1}");
        return new DiagramGeneration().GenerateDiagramAsync(Factory.CreateDatabaseStructure(schemas), ids, columns, options ?? new(), "{}");
    }
}

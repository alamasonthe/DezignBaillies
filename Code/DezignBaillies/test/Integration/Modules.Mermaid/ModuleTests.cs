using System.Reflection;
using System.Text.Json;
using DezignBaillies.Application;
using DezignBaillies.Application.Diagrams;
using DezignBaillies.Application.Structure;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.Diagrams;
using Xunit;

namespace Integration;

[Trait("Nature", "Integration")]
public class ModuleTests
{
    [Theory]
    [InlineData(ColumnDisplayEnum.All)]
    [InlineData(ColumnDisplayEnum.None)]
    public async Task DeclaredGeneratorExportsTheSelectedDiagram(ColumnDisplayEnum display)
    {
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "module.json")));
        var contribution = Assert.Single(manifest.RootElement.GetProperty("contributions").EnumerateArray());
        Assert.Equal("DiagramGeneration", contribution.GetProperty("type").GetString());
        Assert.True(contribution.GetProperty("active").GetBoolean());
        Assert.Equal("mermaid", contribution.GetProperty("format").GetString());
        Assert.Equal("mmd", contribution.GetProperty("fileExtension").GetString());
        var entry = Assert.Single(contribution.GetProperty("entryPoints").EnumerateArray());
        var assembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, entry.GetProperty("assembly").GetString()!));
        var type = assembly.GetType(entry.GetProperty("className").GetString()!, true)!;
        var generator = Assert.IsAssignableFrom<IDiagramGeneration>(Activator.CreateInstance(type));

        var factory = new EntityFactory();
        var id = factory.CreateColumn("Id", "int", false);
        var owner = factory.CreateColumn("CustomerId", "int", false);
        var customers = factory.CreateTable("sales", "Customers", [id], factory.CreatePrimaryKey(null, [id]), []);
        var orders = factory.CreateTable("sales", "Orders", [owner], null,
            [factory.CreateForeignKey("Buyer", customers, [(owner, id)])]);
        var schema = factory.CreateSchema(null, "sales", [customers, orders], [], [], []);
        var service = new DiagramContentService(factory, new DatabaseExplorationService(), new ObjectDependencyService());
        var content = service.GetContent(factory.CreateDatabaseStructure([schema]), null, display, null);

        var text = await generator.GenerateDiagramAsync(content.Structure, content.TableIds, content.ColumnIds, new DiagramOptions(), "{}");

        Assert.StartsWith("erDiagram", text);
        Assert.Contains("direction LR", text);
        Assert.Contains("table1[\"Customers\"]", text);
        Assert.Contains("table2[\"Orders\"]", text);
        Assert.Contains("table1 ||..o{ table2 : \"Buyer\"", text);
        if (display == ColumnDisplayEnum.All)
        {
            Assert.Contains("int CustomerId FK", text);
            Assert.Contains("%% column table2 1 table2.1", text);
        }
        else
        {
            Assert.DoesNotContain("CustomerId", text);
            Assert.DoesNotContain("%% column", text);
        }
    }
}

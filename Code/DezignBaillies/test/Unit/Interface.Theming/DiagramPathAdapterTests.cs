using DezignBaillies.Adapters;
using DezignBaillies.Application.Databases;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class DiagramPathAdapterTests
{
    [Theory]
    [InlineData("Sales", "drawio", "Sales.drawio")]
    [InlineData("Été 2026", "mmd", "Été 2026.mmd")]
    [InlineData("Sales.v2", "drawio", "Sales.v2.drawio")]
    [InlineData("a/b\\c:d*e", "drawio", "a_b_c_d_e.drawio")]
    [InlineData("..\\outside", "drawio", "_outside.drawio")]
    [InlineData("con", "drawio", "_con.drawio")]
    [InlineData("LPT1.old", "drawio", "_LPT1.old.drawio")]
    [InlineData("Console", "drawio", "Console.drawio")]
    [InlineData("...", "drawio", "_.drawio")]
    public void NameIsSafeAndHasTheExtensionOfTheDiagram(string databaseName, string extension, string expected)
    {
        Assert.Equal(expected, DiagramPathAdapter.GetFileName(databaseName, new DatabaseDiagram { FileExtension = extension }));
    }

    [Fact]
    public void FileTypeComesFromTheFormat()
    {
        var diagram = new DatabaseDiagram { Format = "mermaid", FileExtension = "mmd" };
        Assert.Equal("mermaid diagram (*.mmd)|*.mmd|All files (*.*)|*.*", DiagramPathAdapter.GetFilter(diagram));
    }
}

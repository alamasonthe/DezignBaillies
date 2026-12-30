using DezignBaillies.Application;
using DezignBaillies.Contracts.Databases;
using SqlServer;
using SqlServer.Migrations;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class MigrationTextTests
{
    [Fact]
    public void SyntaxErrorHasItsPlace()
    {
        var error = Assert.Single(new SqlSyntax().Check("SELECT 1;\nGO\nCREATE TABLE a (b int,, c int);")!);

        Assert.Equal((3, 23), (error.Line, error.Column));
        Assert.Contains(",", error.Message);
        Assert.Empty(new SqlSyntax().Check("SELECT 1;\nGO\nCREATE TABLE a (b int);")!);
    }

    [Theory]
    [InlineData("int", "bigint", true)]
    [InlineData("bigint", "int", false)]
    [InlineData("int", "decimal(12,2)", true)]
    [InlineData("int", "decimal(9,2)", false)]
    [InlineData("varchar(10)", "nvarchar(10)", true)]
    [InlineData("nvarchar(10)", "varchar(max)", false)]
    [InlineData("varchar(max)", "varchar(20)", false)]
    [InlineData("decimal(9,2)", "decimal(10,3)", true)]
    [InlineData("decimal(9,2)", "decimal(9,3)", false)]
    [InlineData("datetime", "date", false)]
    [InlineData("varchar(10)", "int", false)]
    public void TypeChangeThatCanLoseValuesIsRecognized(string oldType, string newType, bool isLossless) =>
        Assert.Equal(isLossless, TypeComparer.IsLossless(oldType, newType));

    [Fact]
    public void ColumnsAreFoundEvenWhenTheirNamesContainTheSeparator()
    {
        var factory = new EntityFactory();
        IList<IColumn> columns = new[] { "a", "a, b", "b", "c" }.Select(name => factory.CreateColumn(name, "int", true)).ToList();

        Assert.Equal(["a", "b", "c"], SqlText.FindColumns("a, b, c", columns)!.Select(column => column.Name));
        Assert.Equal(["a, b"], SqlText.FindColumns("a, b", [columns[1]])!.Select(column => column.Name));
        Assert.Null(SqlText.FindColumns("a, d", columns));
    }

    [Theory]
    [InlineData("/* CREATE */ CREATE VIEW Old AS SELECT 1 AS A", "New", true, "/* CREATE */ ALTER VIEW [dbo].[New] AS SELECT 1 AS A")]
    [InlineData("CREATE VIEW [Same] AS SELECT 1 AS A", "Same", false, "CREATE VIEW [Same] AS SELECT 1 AS A")]
    [InlineData("CREATE PROCEDURE dbo.[it's ]] odd] AS SELECT 1", "it's ] odd", true, "ALTER PROCEDURE dbo.[it's ]] odd] AS SELECT 1")]
    public void TextOfAModuleReceivesItsRealName(string text, string name, bool isAlter, string expected) =>
        Assert.Equal(expected, new ModuleText(text).Write(isAlter, "dbo", name));
}

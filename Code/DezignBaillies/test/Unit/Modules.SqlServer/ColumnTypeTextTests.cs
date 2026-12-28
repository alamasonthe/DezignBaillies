using SqlServer;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ColumnTypeTextTests
{
    [Theory]
    [InlineData("int", 4, 10, 0, "int")]
    [InlineData("varchar", 50, 0, 0, "varchar(50)")]
    [InlineData("nvarchar", 100, 0, 0, "nvarchar(50)")]
    [InlineData("nvarchar", -1, 0, 0, "nvarchar(max)")]
    [InlineData("varbinary", -1, 0, 0, "varbinary(max)")]
    [InlineData("decimal", 9, 18, 2, "decimal(18,2)")]
    [InlineData("datetime2", 8, 27, 7, "datetime2(7)")]
    [InlineData("xml", -1, 0, 0, "xml")]
    public void TypeIsWrittenAsInSql(string name, int maxLength, int precision, int scale, string expected)
    {
        Assert.Equal(expected, ColumnTypeText.Create(name, maxLength, precision, scale));
    }
}

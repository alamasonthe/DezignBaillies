using SqlServer;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ExpressionTextTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("((0))", "0")]
    [InlineData("(getdate())", "getdate()")]
    [InlineData("((1)+(2))", "(1)+(2)")]
    [InlineData("(1)+(2)", "(1)+(2)")]
    [InlineData("(')')", "')'")]
    [InlineData("('a)'+(1))", "'a)'+(1)")]
    [InlineData("([a)]*(2))", "[a)]*(2)")]
    [InlineData("([a)]>(0) OR [b] IS NULL)", "[a)]>(0) OR [b] IS NULL")]
    [InlineData("([a]>(0)) AND ([b]>(0))", "([a]>(0)) AND ([b]>(0))")]
    [InlineData("(1 /* ) */ + 2)", "1 /* ) */ + 2")]
    [InlineData("(1 -- )\n)", "(1 -- )\n)")]
    [InlineData("(NEXT VALUE FOR [dbo].[Numbers])", "NEXT VALUE FOR [dbo].[Numbers]")]
    [InlineData("CREATE DEFAULT dbo.Zero AS (0)", "CREATE DEFAULT dbo.Zero AS (0)")]
    public void OnlyTheParenthesesAroundTheWholeExpressionAreRemoved(string? sql, string? expected)
    {
        Assert.Equal(expected, ExpressionText.RemoveParentheses(sql));
    }
}

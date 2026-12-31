using PostgreSQL;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class ExpressionTextTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("0", "0")]
    [InlineData("((amount * 2) + 1)", "(amount * 2) + 1")]
    [InlineData("(a + 1) * (b + 1)", "(a + 1) * (b + 1)")]
    [InlineData("(')'::text || name)", "')'::text || name")]
    [InlineData("('it''s ('::text || \"a)\")", "'it''s ('::text || \"a)\"")]
    [InlineData("now()", "now()")]
    [InlineData("((a > 0) AND (b > 0))", "(a > 0) AND (b > 0)")]
    public void OnlyTheParenthesesAroundTheWholeExpressionAreRemoved(string? sql, string? expected)
    {
        Assert.Equal(expected, ExpressionText.RemoveParentheses(sql));
    }
}

using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlSyntaxTests
{
    [Fact]
    public void WordsOfTheDialectAreKnownOnce()
    {
        var syntax = new SQLite.SqlSyntax();

        Assert.Contains("AUTOINCREMENT", syntax.Keywords);
        Assert.Contains("GROUP_CONCAT", syntax.Functions);
        Assert.DoesNotContain(syntax.Spans, span => span.IsNested);
        foreach (var words in new[] { syntax.Keywords, syntax.Types, syntax.Functions })
        {
            Assert.Equal(words.Distinct(StringComparer.OrdinalIgnoreCase), words);
            Assert.All(words, word => Assert.Matches("^[A-Z][A-Z0-9_]*$", word));
        }
    }
}

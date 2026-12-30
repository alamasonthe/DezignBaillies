using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlSyntaxTests
{
    [Fact]
    public void WordsOfTheDialectAreKnownOnce()
    {
        var syntax = new PostgreSQL.SqlSyntax();

        Assert.Contains("ELSIF", syntax.Keywords);
        Assert.Contains("JSONB_AGG", syntax.Functions);
        Assert.Contains("TIMESTAMPTZ", syntax.Types);
        // Frequent names of columns.
        Assert.DoesNotContain(syntax.Keywords, word => word is "LEVEL" or "TYPE" or "NAME" or "VALUE" or "LABEL");
        Assert.Single(syntax.Spans, span => span.IsNested);
        foreach (var words in new[] { syntax.Keywords, syntax.Types, syntax.Functions })
        {
            Assert.Equal(words.Distinct(StringComparer.OrdinalIgnoreCase), words);
            Assert.All(words, word => Assert.Matches("^[A-Z][A-Z0-9_]*$", word));
        }
    }

    [Fact]
    public void ScriptFileHasNoMark()
    {
        Assert.Empty(new PostgreSQL.SqlSyntax().ScriptEncoding.GetPreamble());
        Assert.Equal("utf-8", new PostgreSQL.SqlSyntax().ScriptEncoding.WebName);
    }
}

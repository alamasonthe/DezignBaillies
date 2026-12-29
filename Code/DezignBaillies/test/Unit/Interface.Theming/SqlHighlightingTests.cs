using System.Diagnostics;
using System.Windows.Media;
using Bootstrap;
using DesignSystem.Themes;
using DezignBaillies.Contracts.Comparison;
using DezignBaillies.Contracts;
using DezignBaillies.Contracts.Contributions;
using DezignBaillies.Contracts.ModuleFeatures.SqlSyntax;
using DezignBaillies.Views.Controls;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class SqlHighlightingTests
{
    [Theory]
    [InlineData("SELECT Name FROM t", "SELECT:Keyword FROM:Keyword")]
    [InlineData("select 'from ''where'' x' as a", "select:Keyword 'from ''where'' x':Text as:Keyword")]
    [InlineData("SELECT N'from', '' AS b", "SELECT:Keyword N'from':Text '':Text AS:Keyword")]
    [InlineData("x -- SELECT 'a\nFROM y", "-- SELECT 'a:Comment FROM:Keyword")]
    [InlineData("/* a\nSELECT /* b */ 'c\n*/ FROM", "/* a:Comment SELECT /* b */ 'c:Comment /* b */:Comment */:Comment FROM:Keyword")]
    [InlineData("'a\nSELECT' FROM", "'a:Text SELECT':Text FROM:Keyword")]
    [InlineData("[from]]select] \"where\" FROM", "FROM:Keyword")]
    [InlineData("t.Select, dbo.count(1), #from, SELECT_, from$", "1:Number")]
    [InlineData("count(*), count, COUNT (1) int", "count:Type COUNT:Type 1:Number int:Type")]
    [InlineData("@id + @@rowcount - 12.5e-3 + 0xFF + T1", "@id:Variable @@rowcount:Variable 12.5e-3:Number 0xFF:Number")]
    [InlineData("SELECT*FROM[t]WHERE(1=.5)", "SELECT:Keyword FROM:Keyword WHERE:Keyword 1:Number .5:Number")]
    public void OnlyTheWordsWithAMeaningAreColored(string text, string expected)
    {
        Assert.Equal(expected, string.Join(' ', GetColors(text, new SyntaxStub())));
    }

    [Fact]
    public void EmptyDialectLeavesTheTextWithoutKeywords()
    {
        var syntax = new SyntaxStub { Keywords = [], Types = [], Functions = [], Spans = [], VariablePrefixes = "", NameCharacters = "" };
        Assert.Equal(["1:Number"], GetColors("SELECT 'a' @b 1", syntax));
    }

    [Fact]
    public async Task SQLiteGivesItsOwnDialect()
    {
        // SQLite has no nested comment, and other names and parameters.
        var syntax = await GetSyntaxAsync("sqlite.database-analysis");
        Assert.Equal(["/* /* */:Comment", "SELECT:Keyword", "ifnull:Type", "?1:Variable", ":name:Variable", "X'0A':Text", "LIMIT:Keyword", "5:Number"],
            GetColors("/* /* */ SELECT ifnull(`from`, ?1), :name, X'0A' LIMIT 5", syntax));
    }

    [Theory]
    [InlineData("AS $function$\nBEGIN -- it's\nRETURN 'a';\nEND\n$function$ SELECT",
        "AS:Keyword $function$:Text BEGIN:Keyword -- it's:Comment RETURN:Keyword 'a':Text END:Keyword $function$:Text SELECT:Keyword")]
    [InlineData("$procedure$ x := $q$It's\nSELECT$q$; END $procedure$ IF", "$procedure$:Text $q$It's:Text SELECT$q$:Text END:Keyword $procedure$:Text IF:Keyword")]
    [InlineData("$$it's$$ || $1 || E'It\\'s' || E'a\\\\' AS", "$$it's$$:Text $1:Variable E'It\\'s':Text E'a\\\\':Text AS:Keyword")]
    [InlineData("'a\\' AS a$b$ IS", "'a\\':Text AS:Keyword IS:Keyword")]
    [InlineData("/* /* */ SELECT */ \"from\".\"a\"\"b\" id::integer", "/* /* */ SELECT */:Comment /* */:Comment integer:Type")]
    public async Task PostgreSQLColorsTheBodiesBetweenDollars(string text, string expected)
    {
        Assert.Equal(expected, string.Join(' ', GetColors(text, await GetSyntaxAsync("postgresql.database-analysis"))));
    }

    private static async Task<ISqlSyntax> GetSyntaxAsync(string analysisId)
    {
        using var provider = new ServiceCollection().Initialize(InterfaceTypeEnum.Wpf).BuildServiceProvider();
        await provider.InitializeModulesAsync();
        var factory = provider.GetRequiredService<IEntityFactory>();
        var database = factory.CreateDatabase(1, "Sales", null, factory.CreateConnectionSettings(analysisId, "{}"), null,
            factory.CreateDatabaseStructure([]));
        var syntax = provider.GetRequiredService<ISqlSyntaxService>().GetSyntax(database);
        Assert.NotNull(syntax);
        return syntax;
    }

    [Fact]
    public void LongTextIsColoredQuickly()
    {
        var text = string.Join('\n', Enumerable.Range(0, 3000).Select(i => $"    CASE WHEN c.Id = {i} THEN 'It''s {i}' ELSE COALESCE(c.Name, @name) END AS [Value {i}], -- line {i}"));
        var watch = Stopwatch.StartNew();
        Assert.True(GetColors(text, new SyntaxStub()).Count > 3000);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 5000);
    }

    [Fact]
    public void ColorsStayReadableInEveryTheme()
    {
        foreach (var theme in ThemeCatalog.Themes)
        {
            var roles = theme.Colors.Where(color => color.Key.StartsWith("Code")).ToList();
            Assert.Equal(6, roles.Count);
            foreach (var (role, color) in roles)
                foreach (var background in new[] { "Background", "Selection" })
                    Assert.True(GetContrast(color, theme.Colors[background]) >= 4.5, $"{theme.Name}: {role} on {background}");
        }
    }

    private static IList<string> GetColors(string text, ISqlSyntax syntax)
    {
        var document = new TextDocument(text);
        using var highlighter = new DocumentHighlighter(document, new SqlHighlighting(syntax));
        return document.Lines
            .SelectMany(line => highlighter.HighlightLine(line.LineNumber).Sections)
            .Where(section => section.Color?.Foreground is not null && section.Length > 0)
            .Select(section => $"{document.GetText(section)}:{section.Color.Name.Replace("App.Code", "")}")
            .ToList();
    }

    // Formula of the WCAG.
    private static double GetContrast(string first, string second)
    {
        var values = new[] { GetLuminance(first), GetLuminance(second) };
        return (values.Max() + 0.05) / (values.Min() + 0.05);
    }

    private static double GetLuminance(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        return 0.2126 * GetLinear(color.R) + 0.7152 * GetLinear(color.G) + 0.0722 * GetLinear(color.B);
    }

    private static double GetLinear(byte value)
    {
        var part = value / 255.0;
        return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }

    internal class SpanStub : ISqlSpan
    {
        public SqlSpanEnum Kind { get; set; }
        public required string Start { get; set; }
        public string? End { get; set; }
        public bool IsEndEscapedByDoubling { get; set; }
        public char? EscapeCharacter { get; set; }
        public bool IsTagged { get; set; }
        public bool IsNested { get; set; }
    }

    internal class SyntaxStub : ISqlSyntax
    {
        public IList<string> Keywords { get; set; } = ["SELECT", "FROM", "WHERE", "AS", "CREATE", "VIEW", "CASE", "WHEN", "THEN", "ELSE", "END"];
        public IList<string> Types { get; set; } = ["INT"];
        public IList<string> Functions { get; set; } = ["COUNT", "COALESCE"];
        public IList<ISqlSpan> Spans { get; set; } =
        [
            new SpanStub { Kind = SqlSpanEnum.Comment, Start = "--" },
            new SpanStub { Kind = SqlSpanEnum.Comment, Start = "/*", End = "*/", IsNested = true },
            new SpanStub { Kind = SqlSpanEnum.Text, Start = "'", End = "'", IsEndEscapedByDoubling = true },
            new SpanStub { Kind = SqlSpanEnum.Text, Start = "N'", End = "'", IsEndEscapedByDoubling = true },
            new SpanStub { Kind = SqlSpanEnum.Name, Start = "[", End = "]", IsEndEscapedByDoubling = true },
            new SpanStub { Kind = SqlSpanEnum.Name, Start = "\"", End = "\"", IsEndEscapedByDoubling = true }
        ];
        public string VariablePrefixes { get; set; } = "@";
        public string NameCharacters { get; set; } = "_@#$";

        public IList<ISqlError>? Check(string script) => null;
        public string? WriteMigration(IMigration migration) => null;
    }
}

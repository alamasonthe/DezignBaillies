using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using DesignSystem.Themes;
using DezignBaillies.Views.Controls;
using ICSharpCode.AvalonEdit;
using TestSupport;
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
        Assert.Equal(expected, string.Join(' ', SqlColorReader.GetColors(text, new SqlSyntaxStub())));
    }

    [Fact]
    public void EmptyDialectLeavesTheTextWithoutKeywords()
    {
        var syntax = new SqlSyntaxStub { Keywords = [], Types = [], Functions = [], Spans = [], VariablePrefixes = "", NameCharacters = "" };
        Assert.Equal(["1:Number"], SqlColorReader.GetColors("SELECT 'a' @b 1", syntax));
    }

    // A copy and a drag of the selected text both create this data. It has no clipboard and no window.
    [Fact]
    public void SelectedTextCanBeCopiedOrDragged()
    {
        (string? Text, string? Html) copied = default;
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() =>
        {
            var editor = new TextEditor { SyntaxHighlighting = new SqlHighlighting(new SqlSyntaxStub()), Text = "SELECT Name FROM t" };
            editor.Select(0, 11);
            var data = editor.TextArea.Selection.CreateDataObject(editor.TextArea);
            copied = (data.GetData(DataFormats.UnicodeText) as string, data.GetData(DataFormats.Html) as string);
        }));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.True(error is null, $"{error}");
        Assert.Equal("SELECT Name", copied.Text);

        // The colors of a dark theme would be hard to read on the white page of another program.
        Assert.Contains("SELECT", copied.Html);
        Assert.DoesNotContain("color:", copied.Html);
    }

    [Fact]
    public void LongTextIsColoredQuickly()
    {
        var text = string.Join('\n', Enumerable.Range(0, 3000).Select(i => $"    CASE WHEN c.Id = {i} THEN 'It''s {i}' ELSE COALESCE(c.Name, @name) END AS [Value {i}], -- line {i}"));
        var watch = Stopwatch.StartNew();
        Assert.True(SqlColorReader.GetColors(text, new SqlSyntaxStub()).Count > 3000);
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
}

using System.Text.RegularExpressions;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Contracts.Documentation;
using DocumentationMarkdown;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class MarkdownDocumentationFormatTests
{
    [Fact]
    public void EveryObjectHasItsOwnValidFile()
    {
        string[] names = ["Order", "ORDER", "a.Item", "b.Item", "a/b", "a|b", "a_b", "CON", "nul.txt", "..", "end.", new string('x', 300), new string('x', 299), "Été 1"];
        var paths = Create([.. names.Select(name => new ObjectSheet { Name = name, Kind = "table" })]).Select(file => file.RelativePath).ToList();

        Assert.Equal(names.Length + 1, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("index.md", paths[0]);
        Assert.All(paths.Skip(1), path => Assert.Matches("""^tables/[^<>:"/\\|?*]{0,110}[^. ]\.md$""", path));
        Assert.Equal(["tables/Order.md", "tables/ORDER-2.md", "tables/a.Item.md", "tables/b.Item.md", "tables/a_b-2.md", "tables/a_b-3.md", "tables/a_b.md",
            "tables/_CON.md", "tables/_nul.txt.md", "tables/_.md", "tables/end.md"], paths.Skip(1).Take(11));
    }

    [Fact]
    public void LinksGoToTheRightFile()
    {
        var tables = new[] { "a b(1)", "a#b", "Été" }.Select(name => new ObjectSheet { Name = name, Kind = "table" }).ToArray();
        foreach (var table in tables)
            table.LinkLists = [new SheetLinkList { Title = "Depends on", Links = [.. tables.Select(target => new SheetLink { Target = target, Explanation = "by Id" })] }];

        var files = Create(tables);
        var paths = files.Select(file => file.RelativePath).ToHashSet();
        foreach (var (path, text) in files)
        {
            var links = Regex.Matches(text, @"\]\(([^)]*)\)").Select(match => Uri.UnescapeDataString(match.Groups[1].Value)).ToList();
            Assert.Equal(path == "index.md" ? 3 : 4, links.Count);
            Assert.All(links, link => Assert.Contains(path == "index.md" ? link : link[3..], paths));
        }
        Assert.Contains("- [a b(1)](../tables/a%20b%281%29.md) by Id\n", files[1].Text);
    }

    [Fact]
    public void NoTextOfTheDatabaseChangesThePage()
    {
        var table = new ObjectSheet
        {
            Name = "a\r\n# b",
            Kind = "table",
            HasRules = true,
            Fields = [new SheetField { Name = "x|y", DataType = "<b>", Rules = "Default `a`\n| *b* \\", IsKey = true }],
            Properties = [new SheetProperty { Name = "Values", Value = "'a|b',\n'c'" }],
            SqlText = "SELECT '```'\r\nFROM a\r\n"
        };
        var text = Create(table)[1].Text;
        Assert.StartsWith("# a \\# b\n", text);
        Assert.Contains("| Field | Type | Rules |\n| --- | --- | --- |\n| **x\\|y** | \\<b\\> | Default \\`a\\` \\| \\*b\\* \\\\ |\n", text);
        Assert.Contains("| Property | Value |\n| --- | --- |\n| Values | 'a\\|b', 'c' |\n", text);
        Assert.EndsWith("````sql\nSELECT '```'\nFROM a\n````\n", text);
    }

    private static IList<(string RelativePath, string Text)> Create(params IObjectSheet[] sheets) => new MarkdownDocumentationFormat().CreateFiles(new DatabaseDocumentation
    {
        DatabaseName = "Shop",
        Summary = "Objects",
        Chapters = [new DocumentationChapter { Title = "Tables", Sheets = sheets }]
    });
}

using System.Net;
using System.Text.RegularExpressions;
using DezignBaillies.Application.Documentation;
using DezignBaillies.Contracts.Documentation;
using DocumentationHtml;
using Xunit;

namespace Unit;

[Trait("Nature", "Unit")]
public class HtmlDocumentationFormatTests
{
    private static string Trap { get; set; } = "</script><img src=x onerror=\"alert('1')\"> & |";

    [Fact]
    public void NoTextOfTheDatabaseBecomesHtml()
    {
        var table = new ObjectSheet
        {
            Name = Trap,
            Kind = "table",
            Fields = [new SheetField { Name = Trap, DataType = Trap, Rules = Trap, IsKey = true }],
            HasRules = true,
            FieldCountText = "1 field",
            Properties = [new SheetProperty { Name = Trap, Value = Trap }],
            Notices = [Trap],
            TechnicalDetails = [new SheetDetail { Kind = "Index", Name = Trap, Explanation = Trap }],
            TechnicalDetailsText = "1 index"
        };
        var view = new ObjectSheet { Name = "View", Kind = "view", SqlText = $"\r\n  SELECT 1\r\n{Trap}" };
        table.LinkLists = [new SheetLinkList { Title = "Used in SQL by", Links = [new SheetLink { Target = view, Explanation = Trap }] }];
        view.LinkLists = [new SheetLinkList { Title = "Uses", Links = [new SheetLink { Target = table, Explanation = "table" }] }];

        var page = Create(Trap, table, view);
        Assert.DoesNotContain("<img", page);
        Assert.DoesNotContain("onerror=\"", page);
        Assert.Single(Regex.Matches(page, "</script>"));

        // The name of the database is 3 times in the page: its title, its contents and its overview. The other texts are complete.
        Assert.Equal(3 + 3 + 3 + 4 + 2 + 2, Regex.Matches(page, Regex.Escape(WebUtility.HtmlEncode(Trap))).Count);
        Assert.Contains("<pre>\n\n  SELECT 1\n", page);

        // The script reads the page, and never contains a text of the database.
        var script = page[page.LastIndexOf("<script>", StringComparison.Ordinal)..];
        Assert.DoesNotContain("alert", script);
        Assert.DoesNotContain("innerHTML", script);
    }

    [Fact]
    public void PageNeedsNothingElseAndItsLinksWork()
    {
        var tables = new[] { "a.Item", "b.Item" }.Select(name => new ObjectSheet { Name = name, Kind = "table" }).ToArray();
        foreach (var table in tables)
            table.LinkLists = [new SheetLinkList { Title = "Depends on", Links = [.. tables.Select(target => new SheetLink { Target = target })] }];

        var page = Create("Shop", tables);
        Assert.DoesNotMatch("https?:", page);
        Assert.DoesNotMatch("(src|url)\\s*[=(]", page);
        var ids = Regex.Matches(page, "id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(ids.Distinct(), ids);
        Assert.Empty(Regex.Matches(page, "href=\"#([^\"]+)\"").Select(match => match.Groups[1].Value).Except(ids));
        Assert.Contains("<a href=\"#object-2\">b.Item</a>", page);
    }

    private static string Create(string name, params IObjectSheet[] sheets) => Assert.Single(new HtmlDocumentationFormat().CreateFiles(new DatabaseDocumentation
    {
        DatabaseName = name,
        Summary = "2 objects",
        Chapters = [new DocumentationChapter { Title = "Tables", Sheets = sheets }]
    })).Text;
}

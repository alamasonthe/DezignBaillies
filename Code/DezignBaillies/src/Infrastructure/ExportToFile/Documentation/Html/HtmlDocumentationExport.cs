using System.Net;
using System.Text;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Export;

namespace ExportToFile.Documentation.Html;

/// <summary>Writes one page that contains everything it needs, so it can be opened without the application and without Internet.</summary>
internal class HtmlDocumentationExport(TimeProvider time) : IExport<IDatabaseDocumentation>
{
    public ExportFormatEnum Format { get; set; } = ExportFormatEnum.Html;

    public async Task SaveAsync(IDatabaseDocumentation source, string path)
    {
        using var content = CreateContent(HtmlAdapter.CreatePage(source, time));
        await FileWriter.SaveAsync(content, path);
    }

    // No text of the database goes in the script.
    private static MemoryStream CreateContent(HtmlPageDto content)
    {
        var page = new StringBuilder();
        page.Append($"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
            <title>{Encode(content.DatabaseName)}</title>
            <style>
            {ReadResource("Page.css")}</style>
            </head>
            <body>

            """);
        AddContents(page, content);
        page.Append("<main>\n");
        AddOverview(page, content);
        foreach (var item in content.Chapters.SelectMany(chapter => chapter.Objects))
            AddObject(page, item);
        page.Append($"</main>\n<script>\n{ReadResource("Page.js")}</script>\n</body>\n</html>\n");
        return new MemoryStream(Encoding.UTF8.GetBytes(page.ToString().ReplaceLineEndings("\n")));
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string ReadResource(string name)
    {
        using var reader = new StreamReader(typeof(HtmlDocumentationExport).Assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    private static void AddContents(StringBuilder page, HtmlPageDto content)
    {
        page.Append($"<nav aria-label=\"Contents\">\n<header><a href=\"#overview\">{Encode(content.DatabaseName)}</a>\n");
        if (content.AnalysisText is { } analysis)
            page.Append($"<p class=\"muted\">{Encode(analysis)}</p>\n");
        page.Append("<input id=\"search\" type=\"search\" placeholder=\"Find an object or a column\" aria-label=\"Find an object or a column\"></header>\n<div id=\"contents\">\n");
        foreach (var chapter in content.Chapters)
        {
            page.Append($"<details open><summary>{Encode(chapter.Title)} <span class=\"muted\">{chapter.Objects.Count}</span></summary>\n");
            foreach (var item in chapter.Objects)
                page.Append($"<a href=\"#{item.Id}\">{Encode(item.Name)}</a>\n");
            page.Append("</details>\n");
        }
        page.Append("<p id=\"nothing\" class=\"muted\" hidden>Nothing matches your search.</p>\n</div>\n</nav>\n");
    }

    private static void AddOverview(StringBuilder page, HtmlPageDto content)
    {
        page.Append($"<div id=\"overview\">\n<h1>{Encode(content.DatabaseName)}</h1>\n<p class=\"muted\">{Encode(content.Summary)}</p>\n");
        foreach (var notice in content.Notices)
            page.Append($"<p class=\"notice\">{Encode(notice)}</p>\n");
        foreach (var chapter in content.Chapters)
        {
            page.Append($"<section><h3>{Encode(chapter.Title)}</h3>\n<table><tbody>\n");
            foreach (var item in chapter.Objects)
                page.Append($"<tr><td><a href=\"#{item.Id}\">{Encode(item.Name)}</a></td><td class=\"muted\">{Encode(item.ColumnCountText)}</td></tr>\n");
            page.Append("</tbody></table></section>\n");
        }
        if (content.AbsentText.Length > 0)
            page.Append($"<p class=\"muted absent\">{Encode(content.AbsentText)}</p>\n");
        page.Append("</div>\n");
    }

    private static void AddObject(StringBuilder page, HtmlObjectDto item)
    {
        var facts = item.ColumnCountText.Length == 0 ? item.DatabaseObjectType : $"{item.DatabaseObjectType}, {item.ColumnCountText}";
        page.Append($"<article id=\"{item.Id}\">\n<div class=\"heading\"><h2>{Encode(item.Name)}</h2><span class=\"muted\">{Encode(facts)}</span></div>\n");
        foreach (var notice in item.Notices)
            page.Append($"<p class=\"notice\">{Encode(notice)}</p>\n");
        AddColumns(page, item);
        AddProperties(page, item);
        AddLinks(page, item);
        if (item.Details.Count > 0)
        {
            page.Append($"<details class=\"details\"><summary>Technical details: {Encode(item.DetailSummary)}</summary>\n<ul>\n");
            foreach (var detail in item.Details)
                page.Append($"<li>{Encode(detail.Category)} <strong>{Encode(detail.Name)}</strong> {Encode(detail.Explanation)}</li>\n");
            page.Append("</ul></details>\n");
        }
        // HTML ignores a line break just after the tag, so the one of the text stays.
        if (item.SqlText.Length > 0)
            page.Append($"<details class=\"details\"><summary>SQL of the {Encode(item.DatabaseObjectType)}</summary>\n<pre>\n{Encode(item.SqlText)}</pre></details>\n");
        page.Append("</article>\n");
    }

    private static void AddColumns(StringBuilder page, HtmlObjectDto item)
    {
        if (item.Columns.Count == 0)
            return;

        var hasRules = item.Columns.Any(column => column.Rules.Length > 0);
        page.Append($"<table><thead><tr><th scope=\"col\">{Encode(item.ColumnTitle)}</th><th scope=\"col\">Type</th>{(hasRules ? "<th scope=\"col\">Rules</th>" : "")}</tr></thead>\n<tbody>\n");
        foreach (var column in item.Columns)
        {
            page.Append($"<tr><th scope=\"row\"{(column.IsKey ? " class=\"key\"" : "")}>{Encode(column.Name)}</th><td class=\"muted\">{Encode(column.DataType)}</td>");
            page.Append($"{(hasRules ? $"<td>{Encode(column.Rules)}</td>" : "")}</tr>\n");
        }
        page.Append("</tbody></table>\n");
    }

    // The search only reads the names of the columns, which are headings. "Start" would find every sequence.
    private static void AddProperties(StringBuilder page, HtmlObjectDto item)
    {
        if (item.Properties.Count == 0)
            return;

        page.Append("<table class=\"properties\"><tbody>\n");
        foreach (var property in item.Properties)
            page.Append($"<tr><td class=\"muted\">{Encode(property.Name)}</td><td>{Encode(property.Value)}</td></tr>\n");
        page.Append("</tbody></table>\n");
    }

    private static void AddLinks(StringBuilder page, HtmlObjectDto item)
    {
        if (item.LinkLists.Count == 0)
            return;

        page.Append("<div class=\"links\">\n");
        foreach (var list in item.LinkLists)
        {
            page.Append($"<section><h3>{Encode(list.Title)}</h3><ul>\n");
            foreach (var link in list.Links)
                page.Append($"<li><a href=\"#{link.TargetId}\">{Encode(link.TargetName)}</a> <span class=\"muted\">{Encode(link.Explanation)}</span></li>\n");
            page.Append("</ul></section>\n");
        }
        page.Append("</div>\n");
    }
}

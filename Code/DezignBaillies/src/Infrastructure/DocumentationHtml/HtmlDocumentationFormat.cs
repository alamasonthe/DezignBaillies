using System.Net;
using System.Text;
using DezignBaillies.Contracts.Documentation;

namespace DocumentationHtml;

/// <summary>Writes one page that contains everything it needs, so it can be opened without the application and without Internet.</summary>
public class HtmlDocumentationFormat : IDocumentationFormat
{
    public string Name { get; set; } = "HTML";
    public string? FileExtension { get; set; } = "html";

    // No text of the database goes in the script. The ids are numbers, so a name never becomes an address.
    public IList<(string RelativePath, string Text)> CreateFiles(IDatabaseDocumentation documentation)
    {
        var ids = documentation.Chapters.SelectMany(chapter => chapter.Sheets).Index().ToDictionary(item => item.Item, item => $"object-{item.Index + 1}");
        var page = new StringBuilder();
        page.Append($"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
            <title>{Encode(documentation.DatabaseName)}</title>
            <style>
            {ReadResource("Page.css")}</style>
            </head>
            <body>

            """);
        AddContents(page, documentation, ids);
        page.Append("<main>\n");
        AddOverview(page, documentation, ids);
        foreach (var sheet in documentation.Chapters.SelectMany(chapter => chapter.Sheets))
            AddSheet(page, sheet, ids);
        page.Append($"</main>\n<script>\n{ReadResource("Page.js")}</script>\n</body>\n</html>\n");
        return [("index.html", page.ToString().ReplaceLineEndings("\n"))];
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string ReadResource(string name)
    {
        using var reader = new StreamReader(typeof(HtmlDocumentationFormat).Assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    private static void AddContents(StringBuilder page, IDatabaseDocumentation documentation, Dictionary<IObjectSheet, string> ids)
    {
        page.Append($"<nav aria-label=\"Contents\">\n<header><a href=\"#overview\">{Encode(documentation.DatabaseName)}</a>\n");
        if (documentation.AnalysisText is { } analysis)
            page.Append($"<p class=\"muted\">{Encode(analysis)}</p>\n");
        page.Append("<input id=\"search\" type=\"search\" placeholder=\"Find an object or a field\" aria-label=\"Find an object or a field\"></header>\n<div id=\"contents\">\n");
        foreach (var chapter in documentation.Chapters)
        {
            page.Append($"<details open><summary>{Encode(chapter.Title)} <span class=\"muted\">{chapter.Sheets.Count}</span></summary>\n");
            foreach (var sheet in chapter.Sheets)
                page.Append($"<a href=\"#{ids[sheet]}\">{Encode(sheet.Name)}</a>\n");
            page.Append("</details>\n");
        }
        page.Append("<p id=\"nothing\" class=\"muted\" hidden>Nothing matches your search.</p>\n</div>\n</nav>\n");
    }

    private static void AddOverview(StringBuilder page, IDatabaseDocumentation documentation, Dictionary<IObjectSheet, string> ids)
    {
        page.Append($"<div id=\"overview\">\n<h1>{Encode(documentation.DatabaseName)}</h1>\n<p class=\"muted\">{Encode(documentation.Summary)}</p>\n");
        foreach (var notice in documentation.Notices)
            page.Append($"<p class=\"notice\">{Encode(notice)}</p>\n");
        foreach (var chapter in documentation.Chapters)
        {
            page.Append($"<section><h3>{Encode(chapter.Title)}</h3>\n<table><tbody>\n");
            foreach (var sheet in chapter.Sheets)
                page.Append($"<tr><td><a href=\"#{ids[sheet]}\">{Encode(sheet.Name)}</a></td><td class=\"muted\">{Encode(sheet.FieldCountText)}</td></tr>\n");
            page.Append("</tbody></table></section>\n");
        }
        if (documentation.AbsentKindsText.Length > 0)
            page.Append($"<p class=\"muted absent\">{Encode(documentation.AbsentKindsText)}</p>\n");
        page.Append("</div>\n");
    }

    private static void AddSheet(StringBuilder page, IObjectSheet sheet, Dictionary<IObjectSheet, string> ids)
    {
        var facts = sheet.FieldCountText.Length == 0 ? sheet.Kind : $"{sheet.Kind}, {sheet.FieldCountText}";
        page.Append($"<article id=\"{ids[sheet]}\">\n<div class=\"heading\"><h2>{Encode(sheet.Name)}</h2><span class=\"muted\">{Encode(facts)}</span></div>\n");
        foreach (var notice in sheet.Notices)
            page.Append($"<p class=\"notice\">{Encode(notice)}</p>\n");
        AddFields(page, sheet);
        AddProperties(page, sheet);
        AddLinks(page, sheet, ids);
        if (sheet.TechnicalDetails.Count > 0)
        {
            page.Append($"<details class=\"details\"><summary>Technical details: {Encode(sheet.TechnicalDetailsText)}</summary>\n<ul>\n");
            foreach (var detail in sheet.TechnicalDetails)
                page.Append($"<li>{Encode(detail.Kind)} <strong>{Encode(detail.Name)}</strong> {Encode(detail.Explanation)}</li>\n");
            page.Append("</ul></details>\n");
        }
        // HTML ignores a line break just after the tag, so the one of the text stays.
        if (sheet.SqlText.Length > 0)
            page.Append($"<details class=\"details\"><summary>SQL of the {Encode(sheet.Kind)}</summary>\n<pre>\n{Encode(sheet.SqlText)}</pre></details>\n");
        page.Append("</article>\n");
    }

    private static void AddFields(StringBuilder page, IObjectSheet sheet)
    {
        if (sheet.Fields.Count == 0)
            return;

        page.Append($"<table><thead><tr><th scope=\"col\">{Encode(sheet.FieldTitle)}</th><th scope=\"col\">Type</th>{(sheet.HasRules ? "<th scope=\"col\">Rules</th>" : "")}</tr></thead>\n<tbody>\n");
        foreach (var field in sheet.Fields)
        {
            page.Append($"<tr><th scope=\"row\"{(field.IsKey ? " class=\"key\"" : "")}>{Encode(field.Name)}</th><td class=\"muted\">{Encode(field.DataType)}</td>");
            page.Append($"{(sheet.HasRules ? $"<td>{Encode(field.Rules)}</td>" : "")}</tr>\n");
        }
        page.Append("</tbody></table>\n");
    }

    // The search only reads the names of the fields, which are headings. "Start" would find every sequence.
    private static void AddProperties(StringBuilder page, IObjectSheet sheet)
    {
        if (sheet.Properties.Count == 0)
            return;

        page.Append("<table class=\"properties\"><tbody>\n");
        foreach (var property in sheet.Properties)
            page.Append($"<tr><td class=\"muted\">{Encode(property.Name)}</td><td>{Encode(property.Value)}</td></tr>\n");
        page.Append("</tbody></table>\n");
    }

    private static void AddLinks(StringBuilder page, IObjectSheet sheet, Dictionary<IObjectSheet, string> ids)
    {
        if (sheet.LinkLists.Count == 0)
            return;

        page.Append("<div class=\"links\">\n");
        foreach (var list in sheet.LinkLists)
        {
            page.Append($"<section><h3>{Encode(list.Title)}</h3><ul>\n");
            foreach (var link in list.Links)
                page.Append($"<li><a href=\"#{ids[link.Target]}\">{Encode(link.Target.Name)}</a> <span class=\"muted\">{Encode(link.Explanation)}</span></li>\n");
            page.Append("</ul></section>\n");
        }
        page.Append("</div>\n");
    }
}

using System.Text;
using DezignBaillies.Contracts.Documentation;

namespace DocumentationMarkdown;

/// <summary>Writes an index and one file for each object, in one folder for each kind of objects. The links work from a file to another.</summary>
public class MarkdownDocumentationFormat : IDocumentationFormat
{
    private static string IndexName { get; set; } = "index.md";

    public string Name { get; set; } = "Markdown";
    public string? FileExtension { get; set; }

    public IList<(string RelativePath, string Text)> CreateFiles(IDatabaseDocumentation documentation)
    {
        var paths = SheetFileNames.CreatePaths(documentation);
        return documentation.Chapters.SelectMany(chapter => chapter.Sheets)
            .Select(sheet => (paths[sheet], WriteSheet(documentation, sheet, paths)))
            .Prepend((IndexName, WriteIndex(documentation, paths)))
            .ToList();
    }

    private static string WriteIndex(IDatabaseDocumentation documentation, IDictionary<IObjectSheet, string> paths)
    {
        var text = new StringBuilder($"# {MarkdownText.Escape(documentation.DatabaseName)}\n\n{MarkdownText.Escape(documentation.Summary)}\n");
        if (documentation.AnalysisText is { } analysis)
            text.Append($"\n{MarkdownText.Escape(analysis)}\n");
        AddNotices(text, documentation.Notices);
        foreach (var chapter in documentation.Chapters)
        {
            text.Append($"\n## {MarkdownText.Escape(chapter.Title)} ({chapter.Sheets.Count})\n\n");
            foreach (var sheet in chapter.Sheets)
            {
                var fields = sheet.FieldCountText.Length == 0 ? "" : $", {MarkdownText.Escape(sheet.FieldCountText)}";
                text.Append($"- {CreateLink(sheet.Name, paths[sheet])}{fields}\n");
            }
        }
        if (documentation.AbsentKindsText.Length > 0)
            text.Append($"\n{MarkdownText.Escape(documentation.AbsentKindsText)}\n");
        return text.ToString();
    }

    private static string WriteSheet(IDatabaseDocumentation documentation, IObjectSheet sheet, IDictionary<IObjectSheet, string> paths)
    {
        var facts = sheet.FieldCountText.Length == 0 ? sheet.Kind : $"{sheet.Kind}, {sheet.FieldCountText}";
        var text = new StringBuilder($"# {MarkdownText.Escape(sheet.Name)}\n\n");
        text.Append($"{MarkdownText.Escape(Capitalize(facts))} of {CreateLink(documentation.DatabaseName, $"../{IndexName}")}\n");
        AddNotices(text, sheet.Notices);
        AddFields(text, sheet);
        AddProperties(text, sheet);
        foreach (var list in sheet.LinkLists)
        {
            text.Append($"\n## {MarkdownText.Escape(list.Title)}\n\n");
            foreach (var link in list.Links)
                text.Append($"- {CreateLink(link.Target.Name, $"../{paths[link.Target]}")} {MarkdownText.Escape(link.Explanation)}".TrimEnd()).Append('\n');
        }
        if (sheet.TechnicalDetails.Count > 0)
            text.Append("\n## Technical details\n\n");
        foreach (var detail in sheet.TechnicalDetails)
        {
            var name = detail.Name.Length == 0 ? "" : $" **{MarkdownText.Escape(detail.Name)}**";
            text.Append($"- {MarkdownText.Escape(detail.Kind)}{name} {MarkdownText.Escape(detail.Explanation)}".TrimEnd()).Append('\n');
        }
        if (sheet.SqlText.Length > 0)
            text.Append($"\n## SQL\n\n{MarkdownText.CreateCode(sheet.SqlText)}");
        return text.ToString();
    }

    private static string Capitalize(string text) => $"{char.ToUpperInvariant(text[0])}{text[1..]}";

    private static void AddNotices(StringBuilder text, IList<string> notices)
    {
        foreach (var notice in notices)
            text.Append($"\n> {MarkdownText.Escape(notice)}\n");
    }

    private static void AddFields(StringBuilder text, IObjectSheet sheet)
    {
        if (sheet.Fields.Count == 0)
            return;

        text.Append(sheet.HasRules ? $"\n| {sheet.FieldTitle} | Type | Rules |\n| --- | --- | --- |\n" : $"\n| {sheet.FieldTitle} | Type |\n| --- | --- |\n");
        foreach (var field in sheet.Fields)
        {
            var name = field.IsKey ? $"**{MarkdownText.Escape(field.Name)}**" : MarkdownText.Escape(field.Name);
            text.Append($"| {name} | {MarkdownText.Escape(field.DataType)} |{(sheet.HasRules ? $" {MarkdownText.Escape(field.Rules)} |" : "")}\n");
        }
    }

    private static void AddProperties(StringBuilder text, IObjectSheet sheet)
    {
        if (sheet.Properties.Count > 0)
            text.Append("\n| Property | Value |\n| --- | --- |\n");
        foreach (var property in sheet.Properties)
            text.Append($"| {MarkdownText.Escape(property.Name)} | {MarkdownText.Escape(property.Value)} |\n");
    }

    // Each part of the path is encoded, but not the separators.
    private static string CreateLink(string name, string path) =>
        $"[{MarkdownText.Escape(name)}]({string.Join('/', path.Split('/').Select(Uri.EscapeDataString))})";
}

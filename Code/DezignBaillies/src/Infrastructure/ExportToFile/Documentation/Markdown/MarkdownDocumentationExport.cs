using System.Text;
using DezignBaillies.Contracts.Documentation;
using DezignBaillies.Contracts.Export;

namespace ExportToFile.Documentation.Markdown;

/// <summary>Writes an index and one file for each object, in one folder for each kind of objects. The links work from a file to another.</summary>
internal class MarkdownDocumentationExport(TimeProvider time) : IExport<IDatabaseDocumentation>
{
    private static string IndexName { get; set; } = "index.md";

    public ExportFormatEnum Format { get; set; } = ExportFormatEnum.Markdown;

    public async Task SaveAsync(IDatabaseDocumentation source, string path)
    {
        if (File.Exists(path))
            throw new IOException($"\"{path}\" is a file, not a folder.");

        var index = MarkdownAdapter.CreateIndex(source, time);
        await SaveTextAsync(WriteIndex(index), Path.Combine(path, IndexName));
        foreach (var item in index.Chapters.SelectMany(chapter => chapter.Objects))
            await SaveTextAsync(WriteObject(index, item), Path.Combine(path, item.Path));
    }

    private static async Task SaveTextAsync(string text, string path)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(text));
        await FileWriter.SaveAsync(content, path);
    }

    private static string WriteIndex(MarkdownIndexDto index)
    {
        var text = new StringBuilder($"# {MarkdownText.Escape(index.DatabaseName)}\n\n{MarkdownText.Escape(index.Summary)}\n");
        if (index.AnalysisText is { } analysis)
            text.Append($"\n{MarkdownText.Escape(analysis)}\n");
        AddNotices(text, index.Notices);
        foreach (var chapter in index.Chapters)
        {
            text.Append($"\n## {MarkdownText.Escape(chapter.Title)} ({chapter.Objects.Count})\n\n");
            foreach (var item in chapter.Objects)
            {
                var columns = item.ColumnCountText.Length == 0 ? "" : $", {MarkdownText.Escape(item.ColumnCountText)}";
                text.Append($"- {CreateLink(item.Name, item.Path)}{columns}\n");
            }
        }
        if (index.AbsentText.Length > 0)
            text.Append($"\n{MarkdownText.Escape(index.AbsentText)}\n");
        return text.ToString();
    }

    private static string WriteObject(MarkdownIndexDto index, MarkdownObjectDto item)
    {
        var facts = item.ColumnCountText.Length == 0 ? item.DatabaseObjectType : $"{item.DatabaseObjectType}, {item.ColumnCountText}";
        var text = new StringBuilder($"# {MarkdownText.Escape(item.Name)}\n\n");
        text.Append($"{MarkdownText.Escape(ObjectText.Capitalize(facts))} of {CreateLink(index.DatabaseName, $"../{IndexName}")}\n");
        AddNotices(text, item.Notices);
        AddColumns(text, item);
        AddProperties(text, item);
        foreach (var list in item.LinkLists)
        {
            text.Append($"\n## {MarkdownText.Escape(list.Title)}\n\n");
            foreach (var link in list.Links)
                text.Append($"- {CreateLink(link.TargetName, $"../{link.TargetPath}")} {MarkdownText.Escape(link.Explanation)}".TrimEnd()).Append('\n');
        }
        if (item.Details.Count > 0)
            text.Append("\n## Technical details\n\n");
        foreach (var detail in item.Details)
        {
            var name = detail.Name.Length == 0 ? "" : $" **{MarkdownText.Escape(detail.Name)}**";
            text.Append($"- {MarkdownText.Escape(detail.Category)}{name} {MarkdownText.Escape(detail.Explanation)}".TrimEnd()).Append('\n');
        }
        if (item.SqlText.Length > 0)
            text.Append($"\n## SQL\n\n{MarkdownText.CreateCode(item.SqlText)}");
        return text.ToString();
    }

    private static void AddNotices(StringBuilder text, IList<string> notices)
    {
        foreach (var notice in notices)
            text.Append($"\n> {MarkdownText.Escape(notice)}\n");
    }

    private static void AddColumns(StringBuilder text, MarkdownObjectDto item)
    {
        if (item.Columns.Count == 0)
            return;

        var hasRules = item.Columns.Any(column => column.Rules.Length > 0);
        text.Append(hasRules ? $"\n| {item.ColumnTitle} | Type | Rules |\n| --- | --- | --- |\n" : $"\n| {item.ColumnTitle} | Type |\n| --- | --- |\n");
        foreach (var column in item.Columns)
        {
            var name = column.IsKey ? $"**{MarkdownText.Escape(column.Name)}**" : MarkdownText.Escape(column.Name);
            text.Append($"| {name} | {MarkdownText.Escape(column.DataType)} |{(hasRules ? $" {MarkdownText.Escape(column.Rules)} |" : "")}\n");
        }
    }

    private static void AddProperties(StringBuilder text, MarkdownObjectDto item)
    {
        if (item.Properties.Count > 0)
            text.Append("\n| Property | Value |\n| --- | --- |\n");
        foreach (var property in item.Properties)
            text.Append($"| {MarkdownText.Escape(property.Name)} | {MarkdownText.Escape(property.Value)} |\n");
    }

    // Each part of the path is encoded, but not the separators.
    private static string CreateLink(string name, string path) =>
        $"[{MarkdownText.Escape(name)}]({string.Join('/', path.Split('/').Select(Uri.EscapeDataString))})";
}

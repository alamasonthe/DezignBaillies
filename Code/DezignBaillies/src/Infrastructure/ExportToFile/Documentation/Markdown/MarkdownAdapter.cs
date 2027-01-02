using System.Text.RegularExpressions;
using DezignBaillies.Contracts.Documentation;

namespace ExportToFile.Documentation.Markdown;

/// <summary>Converts the documentation of a database into one file for each object, whose links go to another file.</summary>
internal static class MarkdownAdapter
{
    private static int LongestName { get; set; } = 100;

    internal static MarkdownIndexDto CreateIndex(IDatabaseDocumentation documentation, TimeProvider time)
    {
        var text = new DocumentationText(documentation);
        var chapters = text.GetChapters();
        var paths = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        foreach (var (title, _, objects) in chapters)
            AddPaths(paths, title, objects, text);
        return new MarkdownIndexDto
        {
            DatabaseName = documentation.DatabaseName,
            Summary = text.GetSummary(),
            AnalysisText = ObjectText.GetAnalysisText(documentation.AnalyzedAt, time),
            AbsentText = text.GetAbsentText(),
            Notices = text.GetNotices(),
            Chapters = chapters.Select(chapter => (chapter.Title, (IList<MarkdownObjectDto>)chapter.Objects.Select(item => CreateObject(item, chapter.DatabaseObjectType, text, paths)).ToList())).ToList()
        };
    }

    private static MarkdownObjectDto CreateObject(object item, string databaseObjectType, DocumentationText text, Dictionary<object, string> paths)
    {
        var columns = text.GetColumns(item);
        return new MarkdownObjectDto
        {
            Path = paths[item],
            Name = text.GetName(item),
            DatabaseObjectType = databaseObjectType,
            ColumnTitle = ObjectText.GetColumnTitle(item),
            ColumnCountText = ObjectText.GetColumnCount(item, columns.Count),
            Columns = columns,
            Properties = ObjectText.GetProperties(item),
            Notices = ObjectText.GetNotices(item, databaseObjectType),
            LinkLists = text.GetLinks(item).Select(list => (list.Title,
                (IList<(string, string, string)>)list.Links.Select(link => (paths[link.Target], text.GetName(link.Target), link.Explanation)).ToList())).ToList(),
            Details = text.GetDetails(item),
            SqlText = ObjectText.GetSqlText(item)
        };
    }

    #region Names of the files

    // Two objects never have the same file, even when only their case or a forbidden character distinguishes them.
    private static void AddPaths(Dictionary<object, string> paths, string title, IList<object> objects, DocumentationText text)
    {
        var folder = CreateFileName(title).ToLowerInvariant();

        // A name that needs no change is given first, so it stays the same in the next export.
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (item, name) in objects.Select(item => (Item: item, Name: text.GetName(item))).OrderBy(item => CreateFileName(item.Name) != item.Name))
        {
            var fileName = CreateFileName(name);
            var uniqueName = fileName;
            for (var number = 2; !usedNames.Add(uniqueName); number++)
                uniqueName = $"{fileName}-{number}";
            paths.Add(item, $"{folder}/{uniqueName}.md");
        }
    }

    // The rules of Windows, which are the strictest. They are written here, because the ones of .NET change with the system.
    private static string CreateFileName(string name)
    {
        var text = Regex.Replace(name, """[\x00-\x1F\x7F<>:"/\\|?*]""", "_", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (text.Length > LongestName)
            text = text[..LongestName];

        // Half of a character made of two parts cannot be written.
        if (char.IsHighSurrogate(text.LastOrDefault()))
            text = text[..^1];
        text = text.Trim(' ', '.');
        var isReserved = Regex.IsMatch(text, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)?(\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return isReserved ? $"_{text}" : text;
    }

    #endregion
}

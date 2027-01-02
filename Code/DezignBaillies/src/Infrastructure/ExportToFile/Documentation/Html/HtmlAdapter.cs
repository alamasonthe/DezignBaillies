using DezignBaillies.Contracts.Documentation;

namespace ExportToFile.Documentation.Html;

/// <summary>Converts the documentation of a database into the content of one page, whose links go to an id.</summary>
internal static class HtmlAdapter
{
    internal static HtmlPageDto CreatePage(IDatabaseDocumentation documentation, TimeProvider time)
    {
        var text = new DocumentationText(documentation);
        var chapters = text.GetChapters();
        var ids = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        foreach (var item in chapters.SelectMany(chapter => chapter.Objects))
            ids.Add(item, $"object-{ids.Count + 1}");
        return new HtmlPageDto
        {
            DatabaseName = documentation.DatabaseName,
            Summary = text.GetSummary(),
            AnalysisText = ObjectText.GetAnalysisText(documentation.AnalyzedAt, time),
            AbsentText = text.GetAbsentText(),
            Notices = text.GetNotices(),
            Chapters = chapters.Select(chapter => (chapter.Title, (IList<HtmlObjectDto>)chapter.Objects.Select(item => CreateObject(item, chapter.DatabaseObjectType, text, ids)).ToList())).ToList()
        };
    }

    private static HtmlObjectDto CreateObject(object item, string databaseObjectType, DocumentationText text, Dictionary<object, string> ids)
    {
        var columns = text.GetColumns(item);
        var details = text.GetDetails(item);
        return new HtmlObjectDto
        {
            Id = ids[item],
            Name = text.GetName(item),
            DatabaseObjectType = databaseObjectType,
            ColumnTitle = ObjectText.GetColumnTitle(item),
            ColumnCountText = ObjectText.GetColumnCount(item, columns.Count),
            Columns = columns,
            Properties = ObjectText.GetProperties(item),
            Notices = ObjectText.GetNotices(item, databaseObjectType),
            LinkLists = text.GetLinks(item).Select(list => (list.Title,
                (IList<(string, string, string)>)list.Links.Select(link => (ids[link.Target], text.GetName(link.Target), link.Explanation)).ToList())).ToList(),
            DetailSummary = ObjectText.GetSummary(details),
            Details = details,
            SqlText = ObjectText.GetSqlText(item)
        };
    }
}
